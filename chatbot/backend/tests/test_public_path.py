"""PUBLIC_URL with a path (https://lms.../chatbot): public pages link under that prefix."""
from __future__ import annotations

import pytest

from app.config import settings


@pytest.mark.parametrize("url, prefix", [
    ("", ""),
    ("https://chatbot.example.uz", ""),
    ("https://chatbot.example.uz/", ""),
    ("https://lms.example.uz/chatbot", "/chatbot"),
    ("https://lms.example.uz/chatbot/", "/chatbot"),
])
def test_public_path(monkeypatch, url, prefix):
    monkeypatch.setattr(settings, "PUBLIC_URL", url)
    assert settings.public_path == prefix


def test_legal_pages_link_under_the_prefix(client, monkeypatch):
    monkeypatch.setattr(settings, "PUBLIC_URL", "https://lms.example.uz/chatbot")
    for page in ("/privacy", "/terms", "/data-deletion"):
        text = client.get(page).text
        assert 'href="/chatbot/privacy"' in text, page
        assert 'href="/privacy"' not in text and 'href="/data-deletion"' not in text, page
    assert 'action="/chatbot/data-deletion"' in client.get("/data-deletion").text


def test_legal_pages_on_own_domain_keep_root_links(client, monkeypatch):
    monkeypatch.setattr(settings, "PUBLIC_URL", "https://chatbot.example.uz")
    assert 'href="/terms"' in client.get("/privacy").text


def test_oauth_result_page_returns_to_the_panel(client, monkeypatch):
    monkeypatch.setattr(settings, "PUBLIC_URL", "https://lms.example.uz/chatbot")
    text = client.get("/connect/callback?code=x").text
    assert 'href="/chatbot/"' in text


def test_status_urls_follow_public_url(client, monkeypatch):
    from app.services.agent_status import legal_urls

    urls = legal_urls("https://lms.example.uz/chatbot")
    assert urls["privacy"] == "https://lms.example.uz/chatbot/privacy"
    assert urls["deauthorize"] == "https://lms.example.uz/chatbot/connect/deauthorize"
