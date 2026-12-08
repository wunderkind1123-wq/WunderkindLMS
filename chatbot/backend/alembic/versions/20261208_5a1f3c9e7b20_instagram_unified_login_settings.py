"""instagram unified login settings

Data only (no schema change). Instagram moved from "Instagram API with
Instagram Login" to "Instagram API with Unified Login" (Facebook Login for
Business), so the panel keys are renamed — values are kept as they are:

  IG_APP_ID     -> META_APP_ID
  IG_APP_SECRET -> META_APP_SECRET   (stays encrypted; the cipher is not key-bound)

A key already saved under its new name wins; the old row is then dropped.
A stored GRAPH_API_VERSION (hidden key, was v23.0) is removed so the new
default v26.0 applies. The new META_CONFIG_ID is entered in the panel.

Revision ID: 5a1f3c9e7b20
Revises: 3271adcbefbb
Create Date: 2026-12-08 12:00:00.000000

"""
from typing import Sequence, Union

from alembic import op
import sqlalchemy as sa

# revision identifiers, used by Alembic.
revision: str = '5a1f3c9e7b20'
down_revision: Union[str, Sequence[str], None] = '3271adcbefbb'
branch_labels: Union[str, Sequence[str], None] = None
depends_on: Union[str, Sequence[str], None] = None

_RENAMES = (("IG_APP_ID", "META_APP_ID"), ("IG_APP_SECRET", "META_APP_SECRET"))


def _rename(old: str, new: str) -> None:
    params = {"old": old, "new": new}
    op.execute(sa.text(
        "UPDATE settings SET key = :new WHERE key = :old "
        "AND NOT EXISTS (SELECT 1 FROM settings WHERE key = :new)"
    ).bindparams(**params))
    op.execute(sa.text("DELETE FROM settings WHERE key = :old").bindparams(old=old))


def upgrade() -> None:
    for old, new in _RENAMES:
        _rename(old, new)
    op.execute(sa.text("DELETE FROM settings WHERE key = 'GRAPH_API_VERSION'"))


def downgrade() -> None:
    for old, new in _RENAMES:
        _rename(new, old)
    op.execute(sa.text("DELETE FROM settings WHERE key = 'META_CONFIG_ID'"))
