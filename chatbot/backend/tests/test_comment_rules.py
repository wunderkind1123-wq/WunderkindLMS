"""Izohlarga javob qoidalari: spamga jim turish va paneldagi qo'shimcha qoidalar."""
from __future__ import annotations

import asyncio

from app.config import settings
from app.instagram.models import IncomingEvent
from app.models_ai import AgentOutput, LeadInfo


def _out(reply: str, *, intent: str = "spam", escalate: bool = False) -> AgentOutput:
    return AgentOutput(
        reply=reply, language="uz-Latn", intent=intent, lead_score=0,
        is_hot_lead=False, move_to_dm=False, escalate_to_human=escalate, lead=LeadInfo(),
    )


def _event(kind: str = "comment") -> IncomingEvent:
    return IncomingEvent(kind=kind, text="Arzon kredit! t.me/spam", sender_id="u1",
                         username="spammer", comment_id="c1", media_id="m1")


def _patch(monkeypatch, pipeline, out: AgentOutput, sent: list, alerts: list):
    async def fake_reply(comment_id, message):
        sent.append(("comment", message))
        return {"id": "r1"}

    async def fake_private(comment_id, message):
        sent.append(("private", message))
        return {}

    async def fake_dm(user_id, message):
        sent.append(("dm", message))
        return {"message_id": "x"}

    async def fake_handle(text, **kwargs):
        return out

    async def fake_alert(*a, **k):
        alerts.append(a)

    async def noop(*a, **k):
        return {}

    async def fake_context(user_id, limit=40, *, channel="instagram"):
        return None

    async def fake_bump(key, seconds):
        return 1

    async def not_seen(*a, **k):
        return False

    monkeypatch.setattr(pipeline.instagram, "reply_to_comment", fake_reply)
    monkeypatch.setattr(pipeline.instagram, "send_private_reply", fake_private)
    monkeypatch.setattr(pipeline.instagram, "send_dm", fake_dm)
    monkeypatch.setattr(pipeline._agent, "handle", fake_handle)
    monkeypatch.setattr(pipeline.leads_client, "log_message", noop)
    monkeypatch.setattr(pipeline.leads_client, "push", noop)
    monkeypatch.setattr(pipeline.leads_client, "fetch_context", fake_context)
    monkeypatch.setattr(pipeline.notifier, "notify_hot_lead", fake_alert)
    monkeypatch.setattr(pipeline.store, "bump_rate", fake_bump)


def test_empty_reply_on_comment_sends_nothing(monkeypatch):
    from app.processing import pipeline

    sent, alerts = [], []
    _patch(monkeypatch, pipeline, _out(""), sent, alerts)
    asyncio.run(pipeline.process_event(_event()))
    assert sent == []
    assert alerts == []


def test_silent_comment_still_alerts_staff_when_escalated(monkeypatch):
    from app.processing import pipeline

    sent, alerts = [], []
    _patch(monkeypatch, pipeline, _out("  ", intent="complaint", escalate=True), sent, alerts)
    asyncio.run(pipeline.process_event(_event()))
    assert sent == []
    assert len(alerts) == 1


def test_normal_comment_reply_still_delivered(monkeypatch):
    from app.processing import pipeline

    sent, alerts = [], []
    _patch(monkeypatch, pipeline, _out("Rahmat, xursandmiz!", intent="greeting"), sent, alerts)
    asyncio.run(pipeline.process_event(_event()))
    assert sent == [("comment", "Rahmat, xursandmiz!")]


def test_question_comment_gets_ai_written_direct(monkeypatch):
    """3-tur: izohga qisqa javob + Direktga AI yozgan aniq javob."""
    from app.processing import pipeline

    out = _out("Direktingizni tekshiring, javob yozdik 😊", intent="price_question")
    out.move_to_dm = True
    out.dm_message = "Assalomu alaykum! Qabul davom etyapti. Farzandingiz nechanchi sinfda o'qiydi?"
    sent, alerts = [], []
    _patch(monkeypatch, pipeline, out, sent, alerts)

    async def noop_mark(*a, **k):
        return None
    monkeypatch.setattr(pipeline.store, "mark_sent", noop_mark)

    asyncio.run(pipeline.process_event(_event()))
    assert sent[0] == ("comment", "Direktingizni tekshiring, javob yozdik 😊")
    assert sent[1][0] == "private"
    assert sent[1][1].startswith("Assalomu alaykum! Qabul davom etyapti.")


def _capture_prompt(monkeypatch):
    from app.agent import core

    seen: dict = {}

    class FakeProvider:
        async def generate(self, system, messages, schema):
            seen["system"] = system
            seen["user"] = messages[-1]["content"]
            return _out("ok", intent="other")

    monkeypatch.setattr(core, "get_provider", lambda: FakeProvider())
    return core, seen


def test_panel_comment_rules_reach_ai_only_for_comments(monkeypatch):
    core, seen = _capture_prompt(monkeypatch)
    monkeypatch.setattr(settings, "KB_COMMENT_RULES", "- Bitiruv postida faqat tabrik yoz.")

    asyncio.run(core.SalesAgent().handle("Tabriklaymiz!", is_comment=True))
    assert "Bitiruv postida faqat tabrik yoz." in seen["user"]
    assert "Instagram izohlariga javob berish qoidalari" in seen["system"]

    asyncio.run(core.SalesAgent().handle("Salom", is_comment=False))
    assert "Bitiruv postida" not in seen["user"]


def test_empty_panel_rules_add_nothing(monkeypatch):
    core, seen = _capture_prompt(monkeypatch)
    monkeypatch.setattr(settings, "KB_COMMENT_RULES", "   ")
    asyncio.run(core.SalesAgent().handle("Narxi?", is_comment=True))
    assert "Maktab belgilagan izoh qoidalari" not in seen["user"]
