#!/usr/bin/env python3

from __future__ import annotations

import re
import sys
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
DOCS = ROOT / "docs"

REQUIRED_FRONTMATTER = {
    "title",
    "summary",
    "kind",
    "status",
    "audience",
    "last_verified",
    "source_paths",
    "related",
}

REQUIRED_SECTIONS_BY_KIND = {
    "format": [
        "Overview",
        "File Location",
        "Encoding / Binary Layout",
        "Loader / Viewer Support",
        "Current Knowledge",
        "Implemented",
        "Missing",
        "Unknowns",
        "Examples",
        "References",
    ],
    "concept": [
        "Overview",
        "Render / Data Flow",
        "Current State",
        "Implemented",
        "Missing",
        "Entry Points",
        "References",
    ],
    "project": [
        "Purpose",
        "Responsibilities",
        "Entry Points",
        "Dependencies",
        "Build / Test",
        "Current State",
    ],
}

SECTION_EXCEPTIONS = {
    "projects/rse-implementation-plan.md": [
        "Purpose",
        "Scope",
        "What we have",
        "What we are missing",
        "Completed In This Pass",
        "Remaining Work",
        "How to test",
        "Deliverables",
    ],
}


def parse_frontmatter(text: str, path: Path) -> tuple[dict[str, str], str]:
    lines = text.splitlines()
    if not lines or lines[0].strip() != "---":
        raise ValueError(f"{path}: missing opening frontmatter fence")

    try:
        end = lines.index("---", 1)
    except ValueError as exc:
        raise ValueError(f"{path}: missing closing frontmatter fence") from exc

    frontmatter_lines = lines[1:end]
    body = "\n".join(lines[end + 1 :])

    data: dict[str, str] = {}
    current_key: str | None = None
    current_multiline: list[str] = []

    def flush_current() -> None:
        nonlocal current_key, current_multiline
        if current_key is None:
            return
        data[current_key] = "\n".join(current_multiline).rstrip()
        current_key = None
        current_multiline = []

    for raw in frontmatter_lines:
        if not raw.strip():
            continue
        if raw.startswith("  - ") and current_key is not None:
            current_multiline.append(raw[4:])
            continue

        flush_current()

        if ":" not in raw:
            raise ValueError(f"{path}: malformed frontmatter line: {raw!r}")

        key, value = raw.split(":", 1)
        key = key.strip()
        value = value.strip()

        current_key = key
        if value:
            current_multiline = [value]
        else:
            current_multiline = []

    flush_current()
    return data, body


def extract_sections(body: str) -> list[str]:
    return re.findall(r"^##\s+(.+)$", body, flags=re.MULTILINE)


def validate_page(path: Path) -> list[str]:
    issues: list[str] = []
    text = path.read_text(encoding="utf-8")

    try:
        frontmatter, body = parse_frontmatter(text, path)
    except ValueError as exc:
        return [str(exc)]

    missing_frontmatter = sorted(REQUIRED_FRONTMATTER - set(frontmatter))
    if missing_frontmatter:
        issues.append(f"{path}: missing frontmatter keys: {', '.join(missing_frontmatter)}")

    kind = frontmatter.get("kind")
    if not kind:
        return issues

    sections = extract_sections(body)
    relative = path.relative_to(DOCS).as_posix()
    required_sections = SECTION_EXCEPTIONS.get(relative, REQUIRED_SECTIONS_BY_KIND.get(kind, []))

    missing_sections = [section for section in required_sections if section not in sections]
    if missing_sections:
        issues.append(f"{path}: missing sections for kind '{kind}': {', '.join(missing_sections)}")

    return issues


def main() -> int:
    markdown_files = sorted(DOCS.rglob("*.md"))
    issues: list[str] = []

    for path in markdown_files:
        issues.extend(validate_page(path))

    if issues:
        print("Documentation validation failed:\n")
        for issue in issues:
            print(f"- {issue}")
        return 1

    print(f"Documentation validation passed for {len(markdown_files)} markdown files.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
