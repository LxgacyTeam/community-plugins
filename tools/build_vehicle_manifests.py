import argparse
import json
import re
import sys
from datetime import datetime, timezone
from pathlib import Path
from zipfile import BadZipFile, ZipFile

from manifest_media import with_media_urls


ROOT = Path(__file__).resolve().parents[1]
PLATFORMS = ("win", "linux", "macos")
MEDIA = {
    "preview": ("preview.png", 8 * 1024 * 1024),
    "readmeRu": ("readme-ru.md", 1024 * 1024),
    "readmeEn": ("readme-en.md", 1024 * 1024),
}


def version_key(version):
    match = re.fullmatch(
        r"([0-9]+(?:\.[0-9]+){1,3})(?:-([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?"
        r"(?:\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?", version
    )
    if not match or len(version) > 64:
        raise ValueError(f"invalid version: {version}")
    numbers = tuple(map(int, match[1].split(".")))
    if any(number > 2**63 - 1 for number in numbers):
        raise ValueError(f"invalid version: {version}")
    prerelease = match[2]
    parts = tuple((0, int(part)) if part.isdigit() else (1, part)
                  for part in prerelease.split(".")) if prerelease else ()
    return numbers + (0,) * (4 - len(numbers)), prerelease is None, parts


def read_release(path, platform):
    with ZipFile(path) as archive:
        info = archive.getinfo("manifest.json")
        if info.file_size > 64 * 1024:
            raise ValueError("manifest.json exceeds 64 KiB")
        manifest = json.loads(archive.read(info).decode("utf-8-sig"))
        if manifest.get("manifestVersion") != 1 or manifest.get("type") != "vehicle":
            raise ValueError("expected a version 1 vehicle manifest")
        if manifest.get("platforms") != [platform]:
            raise ValueError(f"expected platforms: [\"{platform}\"] to match the filename")
        if not any(member.startswith(platform + "/") and member.endswith(".carbundle")
                   for member in archive.namelist()):
            raise ValueError(f"missing .carbundle in {platform}/")

        metadata = {key: manifest.get(key, "") for key in
                    ("name", "guid", "prefab", "fallback", "version", "author", "website")}
        if not all(isinstance(value, str) for value in metadata.values()):
            raise ValueError("expected text in vehicle metadata")
        prefab = metadata["prefab"]
        if (not re.fullmatch(r"[A-Za-z0-9][A-Za-z0-9_.-]{1,63}", prefab)
                or metadata["guid"] != "vehicle." + prefab):
            raise ValueError("invalid prefab or GUID")
        if not metadata["name"].strip():
            raise ValueError("missing vehicle name")
        version = version_key(metadata["version"])
        timestamp = int(datetime(*info.date_time, tzinfo=timezone.utc).timestamp())
        return version, metadata, timestamp


def plan_vehicle(directory):
    releases = []
    release_dir = directory / "releases"
    locations = (directory, release_dir) if release_dir.is_dir() else (directory,)
    for location in locations:
        for path in sorted(location.iterdir()):
            stem, _, platform = path.stem.rpartition("-")
            if not (path.is_file() and path.suffix == ".zip" and stem and platform in PLATFORMS):
                continue
            try:
                version, metadata, timestamp = read_release(path, platform)
            except (BadZipFile, KeyError, TypeError, ValueError, AttributeError) as error:
                raise ValueError(f"{path.relative_to(ROOT)}: {error}") from error
            releases.append((version, platform, path, metadata, timestamp))
    if not releases:
        return {}

    latest = max(release[0] for release in releases)
    selected = sorted((release for release in releases if release[0] == latest),
                      key=lambda release: PLATFORMS.index(release[1]))
    metadata = selected[0][3]
    downloads = {}
    assets = {}
    for _, platform, path, release_metadata, _ in selected:
        if platform in downloads:
            raise ValueError(f"{directory.name}: duplicate {platform} archive for {metadata['version']}")
        if release_metadata != metadata:
            raise ValueError(f"{path.relative_to(ROOT)}: metadata differs across platforms")
        downloads[platform] = path.relative_to(ROOT).as_posix()
        with ZipFile(path) as archive:
            for filename, limit in MEDIA.values():
                if filename in archive.namelist() and filename not in assets:
                    info = archive.getinfo(filename)
                    if info.file_size > limit:
                        raise ValueError(f"{path.relative_to(ROOT)}: {filename} exceeds {limit} bytes")
                    assets[filename] = archive.read(info)

    manager = directory / "manager"
    manifest = {
        "manifestVersion": 1,
        "type": "vehicle",
        **metadata,
        "platforms": list(downloads),
        "github": downloads,
        "codeberg": downloads,
        "size": selected[0][2].stat().st_size,
        "updatedAt": max(release[4] for release in selected),
    }
    for key, (filename, _) in MEDIA.items():
        path = manager / filename
        manifest[key] = path.relative_to(ROOT).as_posix() if filename in assets or path.is_file() else ""
    outputs = {manager / filename: data for filename, data in assets.items()}
    outputs[manager / "manifest.json"] = (
        json.dumps(with_media_urls(manifest), ensure_ascii=False, indent=2) + "\n"
    ).encode("utf-8")
    return outputs


def main():
    parser = argparse.ArgumentParser(description="Generate vehicle manager manifests.")
    parser.add_argument("--model", help="folder name directly under vehicles/ (default: all)")
    args = parser.parse_args()

    directories = sorted(directory for directory in (ROOT / "vehicles").iterdir()
                         if directory.is_dir() and not directory.is_symlink())
    if args.model is not None:
        directories = [directory for directory in directories if directory.name == args.model]
        if not directories:
            parser.error(f"unknown model folder under vehicles/: {args.model!r}")

    plans = [plan_vehicle(directory) for directory in directories]
    if args.model is not None and not plans[0]:
        parser.error(f"no platform ZIPs found for {args.model!r}")
    for plan in plans:
        for path, data in plan.items():
            if not path.is_file() or path.read_bytes() != data:
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_bytes(data)
    print(f"{sum(bool(plan) for plan in plans)} vehicle manifests generated")


if __name__ == "__main__":
    try:
        main()
    except (OSError, ValueError, BadZipFile) as error:
        sys.exit(str(error))
