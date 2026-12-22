from urllib.parse import quote, urlsplit


MEDIA_ROOTS = {
    "github": "https://media.githubusercontent.com/media/LxgacyTeam/community-plugins/refs/heads/main",
    "codeberg": "https://codeberg.org/LxgacyTeam/community-plugins/media/branch/main",
}


def media_url(path, provider):
    if not path or urlsplit(path).scheme:
        return path
    return f"{MEDIA_ROOTS[provider]}/{quote(path.lstrip('/'), safe='/')}"


def with_media_urls(manifest):
    result = manifest.copy()
    for provider in MEDIA_ROOTS:
        if provider in manifest:
            result[provider] = {
                platform: media_url(path, provider)
                for platform, path in manifest[provider].items()
            }
    return result
