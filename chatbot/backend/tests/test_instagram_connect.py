"""Instagram API with Unified Login: /connect/callback and the Graph client paths."""
from __future__ import annotations

import asyncio

import httpx
import pytest

from app.config import settings
from app.core.security import create_token

TOKEN = "EAAB-system-user-token-0123456789"
SECRET = "a1b2c3d4e5f6a7b8c9d0"


@pytest.fixture
def meta_app(monkeypatch):
    monkeypatch.setattr(settings, "META_APP_ID", "1234567")
    monkeypatch.setattr(settings, "META_APP_SECRET", SECRET)
    monkeypatch.setattr(settings, "META_CONFIG_ID", "7654321")
    monkeypatch.setattr(settings, "PUBLIC_URL", "https://agent.example.uz")


@pytest.fixture
def graph(monkeypatch):
    """Fake graph.facebook.com; records (method, url, params)."""
    calls: list[tuple[str, str, dict]] = []
    replies: dict[tuple[str, str], tuple[int, dict]] = {
        ("GET", "/v26.0/oauth/access_token"): (200, {"access_token": TOKEN,
                                                      "token_type": "bearer"}),
        ("GET", "/v26.0/me/assigned_instagram_accounts"): (
            200, {"data": [{"id": "17841400000000001", "username": "wunderkind.school"}]}),
        ("POST", "/v26.0/17841400000000001/subscribed_apps"): (200, {"success": True}),
    }

    async def request(self, method, url, *, params=None, **kw):
        path = httpx.URL(url).path
        calls.append((method, url, dict(params or {})))
        status, body = replies.get((method, path), (404, {"error": {"message": "nope"}}))
        return httpx.Response(status, json=body, request=httpx.Request(method, url))

    monkeypatch.setattr(httpx.AsyncClient, "request", request)
    return calls, replies


def _state() -> str:
    return create_token("1", purpose="ig_connect", minutes=15)


def test_callback_connects_with_unified_login(client, meta_app, graph):
    calls, _ = graph
    r = client.get(f"/connect/callback?code=CODE123&state={_state()}")
    assert r.status_code == 200 and "ulandi" in r.text

    token_call = calls[0]
    assert token_call[1] == "https://graph.facebook.com/v26.0/oauth/access_token"
    assert token_call[2] == {"client_id": "1234567", "client_secret": SECRET,
                             "redirect_uri": "https://agent.example.uz/connect/callback",
                             "code": "CODE123"}
    assert calls[1][1].endswith("/v26.0/me/assigned_instagram_accounts")
    method, url, params = calls[2]
    assert (method, url) == ("POST",
                             "https://graph.facebook.com/v26.0/17841400000000001/subscribed_apps")
    assert params["subscribed_fields"] == "messages,comments,messaging_postbacks"
    assert all("instagram.com" not in c[1] for c in calls)

    assert settings.IG_ACCESS_TOKEN == TOKEN
    assert settings.IG_USER_ID == settings.IG_ACCOUNT_ID == "17841400000000001"
    assert settings.IG_USERNAME == "wunderkind.school"


def test_callback_logs_never_contain_the_token(client, meta_app, graph):
    from loguru import logger

    lines: list[str] = []
    sink = logger.add(lambda m: lines.append(str(m)), level="INFO")
    try:
        client.get(f"/connect/callback?code=CODE123&state={_state()}")
    finally:
        logger.remove(sink)
    text = "\n".join(lines)
    assert "IG connect [token]" in text and "IG connect [subscribe]" in text
    assert TOKEN not in text and SECRET not in text and "CODE123" not in text


def test_callback_rejects_bad_state(client, meta_app, graph):
    calls, _ = graph
    r = client.get("/connect/callback?code=abc&state=forged")
    assert r.status_code == 400 and "eskirgan" in r.text
    assert calls == []


def test_callback_without_assigned_account_fails_and_saves_nothing(client, meta_app, graph):
    _, replies = graph
    replies[("GET", "/v26.0/me/assigned_instagram_accounts")] = (200, {"data": []})
    r = client.get(f"/connect/callback?code=abc&state={_state()}")
    assert r.status_code == 400 and "akkaunt tanlanmagan" in r.text
    assert settings.IG_ACCESS_TOKEN == ""


def test_callback_shows_meta_error_on_token_exchange(client, meta_app, graph):
    _, replies = graph
    replies[("GET", "/v26.0/oauth/access_token")] = (
        400, {"error": {"message": "Invalid verification code format.", "code": 100}})
    r = client.get(f"/connect/callback?code=abc&state={_state()}")
    assert r.status_code == 400 and "Invalid verification code format." in r.text


def test_client_sends_through_the_instagram_account_on_graph_facebook(monkeypatch):
    from app.instagram import client as ig_client

    monkeypatch.setattr(ig_client, "_MIN_INTERVAL", 0.0)
    monkeypatch.setattr(settings, "IG_USER_ID", "17841400000000001")
    monkeypatch.setattr(settings, "IG_ACCESS_TOKEN", TOKEN)
    seen: list[str] = []

    async def post(self, url, *, params=None, json=None, **kw):
        seen.append(url)
        return httpx.Response(200, json={"message_id": "m1"},
                              request=httpx.Request("POST", url))

    monkeypatch.setattr(httpx.AsyncClient, "post", post)
    result = asyncio.run(ig_client.instagram.send_message_to({"id": "u1"}, {"text": "Salom"}))
    assert result["sent"] is True
    assert seen == ["https://graph.facebook.com/v26.0/17841400000000001/messages"]


def test_no_token_refresh_left():
    from app.instagram import oauth

    assert not hasattr(oauth, "refresh_token_if_due")
