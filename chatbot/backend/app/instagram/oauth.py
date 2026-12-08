"""Instagram akkauntni ULASH — Instagram API with Unified Login.

Meta yangi ilovalarda "Instagram API with Instagram Login"ni o'chirdi; endi
ulash Facebook Login for Business (config_id) orqali bo'ladi:

  1. POST /api/settings/instagram/connect-url
       -> https://www.facebook.com/{ver}/dialog/oauth?...&config_id=...&state=...
  2. GET  /connect/callback
       -> state (CSRF) tekshiriladi
       -> code -> token: GET graph.facebook.com/{ver}/oauth/access_token
       -> Instagram akkaunt: GET /me/assigned_instagram_accounts
       -> webhook obunasi: POST /{ig-id}/subscribed_apps
       -> ig-id, username va token sozlamalar jadvaliga yoziladi

Token — Business Integration System User tokeni: muddati tugamaydi, shuning
uchun eski ig_refresh_token / refresh_access_token yangilash oqimi YO'Q.
Har bir Graph javobi log'ga yoziladi (token va secret'lar yashiriladi).
"""
from __future__ import annotations

import html
import json
from datetime import datetime, timezone
from urllib.parse import urlencode

import httpx
from fastapi import APIRouter, Request
from fastapi.responses import HTMLResponse
from loguru import logger

from app.config import settings

router = APIRouter(tags=["Instagram ulash"])

GRAPH_BASE = "https://graph.facebook.com"
DIALOG_BASE = "https://www.facebook.com"
# Webhook fields the account is subscribed to on connect
SUBSCRIBED_FIELDS = "messages,comments,messaging_postbacks"
# Response keys whose values are masked in logs
_MASK_KEYS = {"access_token", "client_secret", "refresh_token"}
# Request params whose values are scrubbed from logged response text
_SECRET_PARAMS = ("access_token", "client_secret", "code")


def _version() -> str:
    return settings.GRAPH_API_VERSION.strip("/") or "v26.0"


def _graph_url(path: str) -> str:
    return f"{GRAPH_BASE}/{_version()}/{path.lstrip('/')}"


def _redirect_uri() -> str:
    return f"{settings.PUBLIC_URL.rstrip('/')}/connect/callback"


def _mask(value: str) -> str:
    return f"{value[:6]}…(len={len(value)})" if value else ""


def _scrub(data, secrets: tuple[str, ...]):
    """A copy of a Graph response safe for logs: token-like keys masked and any
    known secret string removed wherever it appears."""
    if isinstance(data, dict):
        return {k: (_mask(str(v)) if k in _MASK_KEYS and v else _scrub(v, secrets))
                for k, v in data.items()}
    if isinstance(data, list):
        return [_scrub(v, secrets) for v in data]
    if isinstance(data, str):
        for s in secrets:
            if s:
                data = data.replace(s, "***")
    return data


async def _graph(method: str, path: str, *, params: dict, step: str) -> tuple[int, dict]:
    """One Graph API call; logs the status and the (scrubbed) body."""
    secrets = tuple(str(params.get(k) or "") for k in _SECRET_PARAMS)
    try:
        async with httpx.AsyncClient(timeout=20.0) as client:
            resp = await client.request(method, _graph_url(path), params=params)
    except httpx.HTTPError as exc:
        logger.error("IG connect [{}] {} {}: ulanish xatosi {}", step, method, path, exc)
        return 0, {"error": {"message": f"Ulanish xatosi: {exc}"}}
    try:
        body = resp.json()
    except ValueError:
        body = {"raw": resp.text[:500]}
    logger.info(
        "IG connect [{}] {} {} -> {}: {}",
        step, method, path, resp.status_code,
        json.dumps(_scrub(body, secrets), ensure_ascii=False)[:2000],
    )
    return resp.status_code, body


def _err(body: dict) -> str:
    err = (body or {}).get("error") or {}
    return str(err.get("error_user_msg") or err.get("message") or body)[:300]


def _page(title: str, body: str, ok: bool = True) -> HTMLResponse:
    color = "#16a34a" if ok else "#dc2626"
    return HTMLResponse(
        f"""<!doctype html><meta charset="utf-8">
<title>{title}</title>
<body style="font-family:system-ui,sans-serif;max-width:640px;margin:60px auto;padding:0 20px;line-height:1.6">
<h2 style="color:{color}">{title}</h2>{body}
<p><a href="{settings.public_path}/" style="display:inline-block;margin-top:12px;padding:10px 16px;background:#4f46e5;color:#fff;border-radius:8px;text-decoration:none">← Admin panelga qaytish</a></p></body>""",
        status_code=200 if ok else 400,
    )


# ===========================================================================
# 1-qadam — Facebook Login for Business oynasi manzili (admin panel so'raydi)
# ===========================================================================
def missing_config() -> list[str]:
    return [
        name
        for name, val in (
            ("Meta App ID", settings.META_APP_ID),
            ("Meta App Secret", settings.META_APP_SECRET),
            ("Config ID", settings.META_CONFIG_ID),
            ("PUBLIC_URL", settings.PUBLIC_URL),
        )
        if not val
    ]


def build_authorize_url(state: str) -> str:
    """Login URL. `state` is a short-lived signed token from the panel:
    without it anyone could open /connect and attach THEIR account to our agent."""
    query = urlencode(
        {
            "client_id": settings.META_APP_ID,
            "redirect_uri": _redirect_uri(),
            "config_id": settings.META_CONFIG_ID,
            "response_type": "code",
            "override_default_response_type": "true",
            "state": state,
        }
    )
    return f"{DIALOG_BASE}/{_version()}/dialog/oauth?{query}"


# ===========================================================================
# 2-qadam — Meta qaytargan `code` ni tokenga almashtirish
# ===========================================================================
class ConnectError(RuntimeError):
    """A failed connect step; the message is shown on the result page."""


@router.get("/connect/callback")
async def connect_callback(request: Request):
    params = request.query_params
    if params.get("error"):
        logger.warning("IG connect: Meta returned error={} reason={}",
                       params.get("error"), params.get("error_reason"))
        return _page(
            "Ruxsat berilmadi",
            f"<p>Meta javobi: <code>{html.escape(params.get('error_description') or params['error'])}</code></p>"
            "<p>Admin paneldan «Ulash» tugmasini qaytadan bosing.</p>",
            ok=False,
        )
    from app.core.security import decode_token

    if not decode_token(params.get("state") or "", purpose="ig_connect"):
        logger.warning("IG connect: state is missing or invalid")
        return _page(
            "Havola eskirgan",
            "<p>Ulash havolasi noto'g'ri yoki muddati o'tgan. Admin paneldan "
            "<b>Sozlamalar → Instagram → «Ulash»</b> tugmasini qaytadan bosing.</p>",
            ok=False,
        )
    code = params.get("code")
    if not code:
        return _page("Xato", "<p><code>code</code> kelmadi.</p>", ok=False)

    try:
        token = await _exchange_code(code)
        account = await _assigned_account(token)
        ig_id = str(account["id"])
        username = str(account.get("username") or "")
        if not username:
            username = str((await _fetch_account(token, ig_id)).get("username") or "")
        subscribed = await _subscribe(token, ig_id)
    except ConnectError as exc:
        return _page("Ulashda xato", f"<p><code>{html.escape(str(exc))}</code></p>", ok=False)
    except Exception as exc:  # noqa: BLE001
        logger.exception("Instagram ulashda kutilmagan xato: {}", exc)
        return _page("Ulashda xato", f"<p><code>{html.escape(str(exc))}</code></p>", ok=False)

    # Ishlab turgan holatda qo'llaymiz (restartsiz). Graph API'da akkauntning
    # bitta ID'si bor — webhook'dagi entry.id va recipient.id ham shu.
    settings.IG_ACCESS_TOKEN = token
    settings.IG_USER_ID = ig_id
    settings.IG_ACCOUNT_ID = ig_id
    settings.IG_USERNAME = username
    settings.IG_TOKEN_ISSUED_AT = datetime.now(timezone.utc).isoformat()

    # Persist — survives container restarts
    from app.runtime_config import push_config

    saved = await push_config(
        {
            "IG_ACCESS_TOKEN": token,
            "IG_USER_ID": ig_id,
            "IG_ACCOUNT_ID": ig_id,
            "IG_USERNAME": username,
            "IG_TOKEN_ISSUED_AT": settings.IG_TOKEN_ISSUED_AT,
        }
    )

    logger.info(
        "Instagram connected: ig_id={} username={} token={} subscribed={} saved={}",
        ig_id, username, _mask(token), subscribed, saved,
    )
    sub_txt = "ha" if subscribed else "YO'Q — log'ni tekshiring"
    saved_txt = "ha" if saved else "YO'Q — qaytadan ulang"
    return _page(
        "Instagram ulandi ✅",
        f"<p>Akkaunt: <b>@{html.escape(username or '—')}</b> (ID <code>{html.escape(ig_id)}</code>)</p>"
        f"<p>Webhook obunasi: <b>{sub_txt}</b></p>"
        f"<p>Sozlamalarga saqlandi: <b>{saved_txt}</b></p>"
        "<p>Endi postingizga izoh yozib yoki DM yuborib sinab ko'ring. "
        "Bu oynani yopib, admin panelga qaytishingiz mumkin.</p>",
        ok=subscribed and saved,
    )


# ===========================================================================
# Graph yordamchilari
# ===========================================================================
async def _exchange_code(code: str) -> str:
    """`code` -> Business Integration System User token."""
    status, body = await _graph(
        "GET", "oauth/access_token", step="token",
        params={
            "client_id": settings.META_APP_ID,
            "client_secret": settings.META_APP_SECRET,
            "redirect_uri": _redirect_uri(),
            "code": code,
        },
    )
    token = (body or {}).get("access_token")
    if status != 200 or not token:
        raise ConnectError(f"Token almashtirish ({status}): {_err(body)}")
    return str(token)


async def _assigned_account(token: str) -> dict:
    """The Instagram account the user assigned in the login dialog: {id, username}."""
    status, body = await _graph(
        "GET", "me/assigned_instagram_accounts", step="ig-account",
        params={"fields": "id,username", "access_token": token},
    )
    if status != 200:
        raise ConnectError(f"Instagram akkauntni olish ({status}): {_err(body)}")
    accounts = [a for a in (body or {}).get("data") or [] if a.get("id")]
    if not accounts:
        raise ConnectError(
            "Login oynasida birorta Instagram akkaunt tanlanmagan. «Ulash»ni qayta "
            "bosing va Instagram akkauntni belgilang."
        )
    if len(accounts) > 1:
        logger.warning("IG connect: {} accounts assigned, using the first: {}",
                       len(accounts), [a.get("username") or a["id"] for a in accounts])
    return accounts[0]


async def _fetch_account(token: str, ig_id: str) -> dict:
    """{id, username} of our Instagram account (empty dict on failure)."""
    status, body = await _graph(
        "GET", ig_id, step="ig-profile",
        params={"fields": "id,username", "access_token": token},
    )
    return body if status == 200 else {}


async def _subscribe(token: str, ig_id: str) -> bool:
    status, body = await _graph(
        "POST", f"{ig_id}/subscribed_apps", step="subscribe",
        params={"subscribed_fields": SUBSCRIBED_FIELDS, "access_token": token},
    )
    return status == 200 and bool((body or {}).get("success", True))


async def ensure_identity() -> bool:
    """Akkauntimiz ID va username'ini bilishimizga KAFOLAT beradi.

    Nima uchun kerak: webhook'da o'z izohimizni aynan shu ID/username bo'yicha
    ajratamiz. Bilmasak — bot o'z javobini begona izoh deb hisoblab, o'ziga
    javob yozadi va cheksiz halqa boshlanadi.
    """
    if not settings.IG_ACCESS_TOKEN:
        return False
    if settings.IG_USER_ID and settings.IG_ACCOUNT_ID and settings.IG_USERNAME:
        return True  # allaqachon ma'lum

    token = settings.IG_ACCESS_TOKEN
    try:
        if settings.IG_USER_ID:
            account = await _fetch_account(token, settings.IG_USER_ID)
        else:
            account = await _assigned_account(token)
    except ConnectError as exc:
        account = {}
        logger.warning("ensure_identity: {}", exc)
    if not account.get("id"):
        logger.error(
            "Akkaunt ID sini aniqlab bo'lmadi — bot o'z izohini tanimasligi va "
            "halqaga tushishi mumkin. Instagram'ni panelda qayta ulang."
        )
        return False

    ig_id = str(account["id"])
    settings.IG_USER_ID = ig_id
    settings.IG_ACCOUNT_ID = ig_id
    settings.IG_USERNAME = str(account.get("username") or settings.IG_USERNAME or "")

    from app.runtime_config import push_config

    await push_config({
        "IG_USER_ID": ig_id,
        "IG_ACCOUNT_ID": ig_id,
        "IG_USERNAME": settings.IG_USERNAME,
    })
    logger.info("Akkaunt aniqlandi: ig_id={} username={}", ig_id, settings.IG_USERNAME)
    return True
