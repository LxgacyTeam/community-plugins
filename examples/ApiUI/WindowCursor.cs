using UnityEngine;

namespace TemplatePlugin
{
    // MadOut2 9.4 native cursor request. Keep it alive through window fade-out.
    // Use a separate object: BepInEx plugins can share their manager GameObject.
    internal sealed class WindowCursor
    {
        private readonly GameObject host;
        private hVR gameUi;
        internal WindowCursor(Transform parent)
        {
            host = new GameObject("Template.WindowCursor");
            host.SetActive(false);
            host.transform.SetParent(parent, false);
            host.AddComponent<CursorRequred>();
        }
        internal void SetVisible(bool visible)
        {
            if (!host || host.activeSelf == visible)
                return;

            if (!gameUi)
                gameUi = Object.FindObjectOfType<hVR>();
            if (gameUi && gameUi.cursor)
                host.SetActive(visible);
        }
        internal void Dispose() { if (host) Object.Destroy(host); }
    }
}
