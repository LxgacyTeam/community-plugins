import argparse
import json
import re
from pathlib import Path
from urllib.parse import quote

from manifest_media import media_url


ROOT = Path(__file__).resolve().parents[1]
PLATFORMS = {"universal": "Universal", "win": "Windows", "linux": "Linux", "macos": "macOS"}
PROVIDERS = {"github": "GitHub", "codeberg": "Codeberg"}


def cell(value):
    value = " ".join((value or "").split())
    return re.sub(r"([\\|`*_<>{}\[\]])", r"\\\1", value) or "—"


def link(label, url):
    url = quote(url, safe="/:%?&=#@!$'+,;~")
    return f"[{label}]({url})"


def about_link(manifest, provider):
    readme = manifest.get("readmeEn") or manifest.get("readmeRu")
    website = manifest.get("website")
    if provider == "codeberg":
        github = "https://github.com/LxgacyTeam/"
        if website and website.startswith(github):
            return ("https://codeberg.org/LxgacyTeam/" + website[len(github):]
                    .replace("/tree/", "/src/branch/", 1).replace("/blob/", "/src/branch/", 1))
    return website or readme


def table(folder, name_column, provider):
    manifests = [
        json.loads(path.read_text(encoding="utf-8-sig"))
        for path in (ROOT / folder).glob("*/manager/manifest.json")
    ]
    manifests.sort(key=lambda manifest: (manifest["name"].casefold(), manifest["guid"].casefold()))
    rows = [
        f"| {name_column} | Author | Version | Supported platforms | About | Download |",
        "| --- | --- | --- | --- | --- | --- |",
    ]
    for manifest in manifests:
        platforms = manifest["platforms"]
        downloads = []
        urls = manifest.get(provider, {})
        for platform in platforms:
            path = urls.get(platform) or (urls.get("universal") if folder == "vehicles" else None)
            if path:
                downloads.append(link(PLATFORMS[platform], media_url(path, provider)))
        about = about_link(manifest, provider)
        columns = (
            cell(manifest["name"]), cell(manifest.get("author")), cell(manifest["version"]),
            ", ".join(PLATFORMS[platform] for platform in platforms),
            link("About", about) if about else "—", ", ".join(downloads) or "—",
        )
        rows.append("| " + " | ".join(columns) + " |")
    return rows


def section_headers(lines):
    fence = None
    for index, line in enumerate(lines):
        marker = re.match(r"^ {0,3}(`{3,}|~{3,})(.*)", line)
        if marker:
            token, suffix = marker.groups()
            if fence is None:
                fence = token
            elif token[0] == fence[0] and len(token) >= len(fence) and not suffix.strip():
                fence = None
            continue
        if fence is None:
            heading = re.match(r"^ {0,3}#{1,2}[ \t]+(.+?)\s*$", line)
            if heading:
                yield index, heading[1]


def update_sections(readme, tables):
    lines = readme.splitlines(keepends=True)
    newline = "\r\n" if "\r\n" in readme else "\n"
    headings = list(section_headers(lines))
    sections = {}
    for position, (start, name) in enumerate(headings):
        if name not in tables:
            continue
        if name in sections:
            raise ValueError(f"README contains more than one '{name}' section")
        end = headings[position + 1][0] if position + 1 < len(headings) else len(lines)
        # Preserve whitespace and the divider separating this section from the next.
        while end > start + 1 and not lines[end - 1].strip():
            end -= 1
        if end > start + 1 and lines[end - 1].strip() == "---":
            end -= 1
            while end > start + 1 and not lines[end - 1].strip():
                end -= 1
        sections[name] = (start + 1, end)

    if "Plugins list" not in sections:
        raise ValueError("README is missing the '## Plugins list' section")
    replacements = []
    for name, (start, end) in sections.items():
        rows = ["", *tables[name]]
        if name == "Plugins list" and "Vehicles list" not in sections:
            rows.extend(["", "## Vehicles list", "", *tables["Vehicles list"]])
        replacements.append((start, end, [row + newline for row in rows]))
    for start, end, replacement in sorted(replacements, reverse=True):
        lines[start:end] = replacement
    return "".join(lines)


def main():
    parser = argparse.ArgumentParser(description="Generate README catalog tables for one host.")
    parser.add_argument("--provider", choices=PROVIDERS, default="github")
    provider = parser.parse_args().provider
    path = ROOT / "README.md"
    original = path.read_bytes()
    updated = update_sections(original.decode("utf-8"), {
        "Plugins list": table("plugins", "Plugin name", provider),
        "Vehicles list": table("vehicles", "Vehicle name", provider),
    }).encode("utf-8")
    if original != updated:
        path.write_bytes(updated)


if __name__ == "__main__":
    main()
