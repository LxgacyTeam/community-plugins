using BigCityLegacy.Api;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace MadOut2.NewChat
{
    [BepInPlugin("com.you.madout2.newchat", "MadOut2 New Chat UI", "0.4.1")]
    [BepInDependency("com.bigcitylegacy.baseplugin", "1.5.0")]
    [LegacyPluginApi(1, LegacyPluginFeatureLevel.ClientOnly)]
    [LegacyPluginActivation(RequiresRestart = true)]
    public class Plugin : BaseUnityPlugin, ILegacyPluginActivation
    {
        private ILegacyPluginContext api;
        private BepInEx.Configuration.ConfigEntry<bool> activation;
        private bool active;
        public bool IsEnabled => active;
        public void Enable() => activation.Value = true;
        public void Disable() => activation.Value = false;

        void Awake()
        {
            api = LegacyPluginApi.CreateContext(this);
            activation = api.Settings.Bind("Activation", "Enabled", true);
            if (api.IsDedicatedServer) return;
            if (!activation.Value) return;

            harmony = new Harmony("com.you.madout2.newchat");
            harmony.PatchAll(typeof(Plugin).Assembly);

            try
            {
                bool patched = false;
                foreach (var methodName in new[] { "Update", "LateUpdate", "FixedUpdate" })
                {
                    var m = AccessTools.Method(typeof(MenuEsc), methodName);
                    if (m == null) continue;
                    harmony.Patch(m,
                        prefix: new HarmonyMethod(typeof(EscHooks).GetMethod(nameof(EscHooks.PrefixMenuEscUpdate))));
                    patched = true;
                }
                if (!patched)
                    Logger.LogWarning("MenuEsc Update/LateUpdate/FixedUpdate not found, rely on InputHooks");
            }
            catch (Exception e)
            {
                Logger.LogWarning("Patch MenuEsc failed: " + e);
            }

            go = new GameObject("NewChatUI");
            DontDestroyOnLoad(go);
            go.AddComponent<NewChatUI>();
            Logger.LogInfo("NewChatUI loaded");

            api.UI.RegisterHotkey("menu", "Enhanced Chat controls", OpenChat, KeyCode.T);
            api.UI.RegisterLauncher("Enhanced Chat", OpenChat);
            active = true;
        }

        private Harmony harmony;
        private GameObject go;
        private void OpenChat() { if (active) ChatHooks.PrefixPressedOnChat(); }

        private void OnDestroy()
        {
            api?.Dispose();
            if (go)
            {
                go.GetComponent<NewChatUI>().CloseChat();
                Destroy(go);
            }
            harmony?.UnpatchSelf();
        }

}

    public static class ChatHooks
    {
        [HarmonyPatch(typeof(NetChat), "LateUpdateManual")]
        [HarmonyPrefix]
        static bool PrefixLateUpdateManual()
        {
            return NewChatUI.Instance == null || !NewChatUI.Instance.IsOpen;
        }

        [HarmonyPatch(typeof(NetChat), "LateUpdateManual")]
        [HarmonyPostfix]
        static void PostfixLateUpdateManual()
        {
            if (NewChatUI.Instance != null && NewChatUI.Instance.IsOpen)
                NewChatUI.Instance.SyncOriginalHiddenState();
        }

        [HarmonyPatch(typeof(NetChat), "LateUpdateManual")]
        [HarmonyTranspiler]
        static IEnumerable<CodeInstruction> MoveChatShortcut(IEnumerable<CodeInstruction> instructions)
        {
            var oldCheck = AccessTools.Method(typeof(Input), nameof(Input.GetKeyDown), new[] { typeof(KeyCode) });
            var newCheck = AccessTools.Method(typeof(ChatHooks), nameof(CheckStockKey));
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(oldCheck)) instruction.operand = newCheck;
                yield return instruction;
            }
        }

        static bool CheckStockKey(KeyCode key) => key != KeyCode.T && Input.GetKeyDown(key);

        [HarmonyPatch(typeof(NetChat), "PressedOnChat")]
        [HarmonyPrefix]
        internal static bool PrefixPressedOnChat()
        {
            var ui = NewChatUI.Instance;
            if (ui == null) return true;
            if (ui.IsOpen) return false;
            if (ui.IsNowTyping()) return false;
            if (!ui.CanShow()) return false;
            if (ui.IsMenuEscActive()) return false;
            if (ui.IsCursorIgnoreAllPressed()) return false;
            if (ui.IsNeedDisableUI()) return false;

            ui.OpenChat();
            return false;
        }

        [HarmonyPatch(typeof(NetChat), "Rpc_NewMessage")]
        [HarmonyPostfix]
        static void PostfixRpc(NetChat.ChatMessageStruct __0)
        {
            NewChatUI.Instance?.PushMessage(__0);
        }

        [HarmonyPatch(typeof(NetChat), "Target_AddChatMessage")]
        [HarmonyPostfix]
        static void PostfixTarget(NetChat.ChatMessageStruct __1)
        {
            NewChatUI.Instance?.PushMessage(__1);
        }

        // 原版 NetUI_ChatItem.SetMsg 结束后，如果实时翻译开着，把原版聊天行的正文替换为译文。
        [HarmonyPatch(typeof(NetUI_ChatItem), "SetMsg")]
        [HarmonyPostfix]
        static void PostfixSetMsg(NetUI_ChatItem __instance)
        {
            NewChatUI.Instance?.ApplyTranslationToOriginalItem(__instance);
        }
    }

    public static class InputHooks
    {
        public static bool AllowUIEscapeRead = false;
        public static bool AllowUIReturnRead = false;

        static bool ShouldBlockEscape()
        {
            var ui = NewChatUI.Instance;
            if (ui == null) return false;
            if (AllowUIEscapeRead) return false;
            if (ui.IsOpen) return true;
            if (EscHooks.JustClosedFrame == Time.frameCount) return true;
            return false;
        }

        static bool ShouldBlockReturn()
        {
            var ui = NewChatUI.Instance;
            if (ui == null) return false;
            if (AllowUIReturnRead) return false;
            if (ui.IsOpen) return true;
            if (EscHooks.JustClosedFrame == Time.frameCount) return true;
            return false;
        }

        static bool IsReturnKeyName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;

            return string.Equals(name, "Return", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(name, "Enter", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(name, "KeypadEnter", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(name, "Keypad Enter", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(name, "Keypad_Enter", StringComparison.OrdinalIgnoreCase);
        }

        [HarmonyPatch(typeof(Input), nameof(Input.GetKeyDown), new[] { typeof(KeyCode) })]
        [HarmonyPrefix]
        static bool PrefixGetKeyDown(KeyCode key, ref bool __result)
        {
            if (key == KeyCode.Escape && ShouldBlockEscape())
            {
                __result = false;
                return false;
            }

            if ((key == KeyCode.Return || key == KeyCode.KeypadEnter) && ShouldBlockReturn())
            {
                __result = false;
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(Input), nameof(Input.GetKey), new[] { typeof(KeyCode) })]
        [HarmonyPrefix]
        static bool PrefixGetKey(KeyCode key, ref bool __result)
        {
            if (key == KeyCode.Escape && ShouldBlockEscape())
            {
                __result = false;
                return false;
            }

            if ((key == KeyCode.Return || key == KeyCode.KeypadEnter) && ShouldBlockReturn())
            {
                __result = false;
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(Input), nameof(Input.GetKeyDown), new[] { typeof(string) })]
        [HarmonyPrefix]
        static bool PrefixGetKeyDownStr(string name, ref bool __result)
        {
            if ((name == "Cancel" || name == "Escape") && ShouldBlockEscape())
            {
                __result = false;
                return false;
            }

            if (IsReturnKeyName(name) && ShouldBlockReturn())
            {
                __result = false;
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(Input), nameof(Input.GetKey), new[] { typeof(string) })]
        [HarmonyPrefix]
        static bool PrefixGetKeyStr(string name, ref bool __result)
        {
            if ((name == "Cancel" || name == "Escape") && ShouldBlockEscape())
            {
                __result = false;
                return false;
            }

            if (IsReturnKeyName(name) && ShouldBlockReturn())
            {
                __result = false;
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(Input), nameof(Input.GetButtonDown), new[] { typeof(string) })]
        [HarmonyPrefix]
        static bool PrefixGetButtonDown(string buttonName, ref bool __result)
        {
            if (buttonName == "Cancel" && ShouldBlockEscape())
            {
                __result = false;
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(Input), nameof(Input.GetButton), new[] { typeof(string) })]
        [HarmonyPrefix]
        static bool PrefixGetButton(string buttonName, ref bool __result)
        {
            if (buttonName == "Cancel" && ShouldBlockEscape())
            {
                __result = false;
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(Input), nameof(Input.GetAxis), new[] { typeof(string) })]
        [HarmonyPrefix]
        static bool PrefixGetAxis(string axisName, ref float __result)
        {
            if (NewChatUI.Instance != null && NewChatUI.Instance.IsOpen &&
                (axisName == "Mouse X" || axisName == "Mouse Y"))
            {
                __result = 0f;
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(Input), nameof(Input.GetAxisRaw), new[] { typeof(string) })]
        [HarmonyPrefix]
        static bool PrefixGetAxisRaw(string axisName, ref float __result)
        {
            if (NewChatUI.Instance != null && NewChatUI.Instance.IsOpen &&
                (axisName == "Mouse X" || axisName == "Mouse Y"))
            {
                __result = 0f;
                return false;
            }
            return true;
        }
    }

    public static class EscHooks
    {
        public static int JustClosedFrame = -1;

        public static bool PrefixMenuEscUpdate()
        {
            var ui = NewChatUI.Instance;
            if (ui == null) return true;
            if (ui.IsOpen) return false;
            if (JustClosedFrame == Time.frameCount) return false;
            return true;
        }
    }

    public class NewChatUI : MonoBehaviour
    {
        public static NewChatUI Instance { get; private set; }

        private const int DefaultMaxCacheMessages = 150;
        private const string CACHE_LIMIT_PREF_KEY = "MadOut2_NewChat_CacheLimit";
        private int _maxCacheMessages = DefaultMaxCacheMessages;
        private const char PREFIX_SEPARATOR = '¦'; // U+00A6

        private const string RECV_PREF_KEY = "MadOut2_ChatTrans_RecvIndex";
        private const string API_PREF_KEY = "MadOut2_ChatTrans_ApiIndex";
        private const string REALTIME_PREF_KEY = "MadOut2_ChatTrans_Realtime";
        private const string AUTO_CLOSE_PREF_KEY = "MadOut2_ChatTrans_AutoClose";
        private const string CHAT_SIZE_PREF_KEY = "ChatSize";
        private const string MANUAL_TRANSLATOR_LANG_PREF_KEY = "MadOut2_ChatTrans_ManualTargetLang";

        class ChatLine
        {
            public uint Id;
            public string Nick;
            public string Message;
            public string DisplayMessage;
            public string TranslatedMessage;
            public Color Color;
            public DateTime Time;
            public bool IsSelf;
            public bool IsMentionSelf;
            public bool IsTranslating;
            public bool IsTranslated;
            public GameObject Row;
        }

        class TranslationTask
        {
            public ChatLine Line;
            public string CacheKey;
            public string Body;
            public string MentionPrefix;
        }

        public bool IsOpen => _isOpen;
        public bool IsSendFeedbackRunning => _sendFeedbackRunning;

        private Canvas _canvas;
        private RectTransform _canvasRect;
        private GameObject _uiRoot;
        private RectTransform _rightPanelRt;
        private RectTransform _messageContent;
        private ScrollRect _scrollRect;
        private Scrollbar _verticalScrollbar;
        private InputField _inputField;
        private InputField _prefixInput;
        private Slider _chatSizeSlider;
        private Text _chatSizeLabel;
        private Text _chatSizeValueText;
        private bool _updatingChatSizeSlider;
        private bool _chatSizeSyncedOnce;
        private static MethodInfo _sizePanelGetCurMethod;
        private static MethodInfo _sizePanelSetCurMethod;
        private Font _font;
        private Sprite _roundSprite;
        private Sprite _roundOutlineSprite;
        private Sprite _circleSprite;
        private Sprite _loadingArcSprite;
        private Sprite _switchOnSprite;
        private Sprite _switchOffSprite;

        private Text _translateToBtnText;
        private Text _translatorApiBtnText;
        private Text _cacheLimitBtnText;
        private GameObject _languageDropdownPopup;
        private GameObject _apiDropdownPopup;
        private GameObject _cacheDropdownPopup;
        private Text _realtimeBtnText;
        private Text _manualTranslatorBtnText;
        private Text _autoCloseBtnText;
        private Text _initializeChatBtnText;
        private Text _sendLoadingText;
        private Text _mentionBtnText;
        private Image _realtimeSwitchImg;
        private Image _manualTranslatorSwitchImg;
        private Image _autoCloseSwitchImg;

        // 手动翻译器面板
        private GameObject _manualTranslatorPanel;
        private InputField _manualSourceInput;
        private Text _manualTargetText;
        private Button _manualTranslateButton;
        private Text _manualTranslateButtonText;
        private Text _manualResultText;
        private int _translatorTargetLangIndex = 0;
        private bool _manualTranslateBusy = false;

        // SEND 按钮反馈
        private Button _sendButton;
        private Text _sendButtonText;
        private RectTransform _sendLoadingRoot;
        private RectTransform _sendLoadingSpinner;
        private bool _sendFeedbackRunning;
        private Coroutine _sendFeedbackCo;

        private readonly List<ChatLine> _allLines = new List<ChatLine>();
        private readonly Dictionary<string, Text> _namedTextCache = new Dictionary<string, Text>();
        private readonly HashSet<uint> _seenIds = new HashSet<uint>();

        // 翻译状态
        private bool _realtimeTranslate = true;
        private int _receiveLangIndex = 0;
        private int _currentApiIndex = 0;
        private int _chatMaxLen = 60;

        private readonly string[] _apiNames = { "B站API", "Google", "MyMemory" };

        private readonly string[] _apiSwitchLabels =
        {
            "切换翻译 API", "Switch translation API", "Сменить API перевода", "翻訳 API を切り替え",
            "번역 API 전환", "Cambiar API de traducción", "Changer l’API de traduction", "Übersetzungs-API wechseln",
            "Mudar API de tradução", "Cambia API di traduzione", "تغيير واجهة الترجمة", "अनुवाद API बदलें",
            "Çeviri API'sini değiştir", "Đổi API dịch", "เปลี่ยน API แปลภาษา", "Zmień API tłumaczenia",
            "Vertaal-API wijzigen", "Змінити API перекладу", "تغییر API ترجمه", "מחליף API תרגום",
            "Αλλαγή API μετάφρασης", "Byt översättnings-API", "Změnit API překladu", "Schimbă API-ul de traducere",
            "Fordítási API váltása", "Ganti API terjemahan", "Tukar API terjemahan", "Palitan ang API ng pagsasalin"
        };

        private readonly string[] _initializeChatLabels =
        {
            "初始化聊天", "Reset chat", "Сбросить чат", "チャットを初期化", "채팅 초기화", "Reiniciar chat",
            "Réinitialiser le chat", "Chat zurücksetzen", "Reiniciar chat", "Reimposta chat", "إعادة تهيئة الدردشة",
            "चैट रीसेट करें", "Sohbeti sıfırla", "Đặt lại trò chuyện", "รีเซ็ตแชต", "Zresetuj czat",
            "Chat opnieuw instellen", "Скинути чат", "بازنشانی چت", "איפוס צ׳אט", "Επαναφορά συνομιλίας",
            "Återställ chatten", "Obnovit chat", "Resetează chatul", "Csevegés visszaállítása", "Atur ulang obrolan",
            "Tetapkan semula sembang", "I-reset ang chat"
        };

        private readonly List<string> _supportedLanguages = new List<string>
        {
            "中文", "English", "Русский", "日本語", "한국어", "Español", "Français", "Deutsch",
            "Português", "Italiano", "العربية", "हिन्दी", "Türkçe", "Tiếng Việt", "ไทย",
            "Polski", "Nederlands", "Українська", "فارسی", "עברית", "Ελληνικά", "Svenska",
            "Čeština", "Română", "Magyar", "Indonesia", "Malaysia", "Filipino"
        };

        // 每行 24 个 UI 字符串；第 4 位保留为空（不再使用外部翻译列）。
        private readonly string[][] _uiTranslations = new string[][]
        {
            new string[] { "原版聊天大小", "语言", "翻译 API", "实时翻译", "", "翻译器", "提及", "自动关闭", "发送", "发送中...", "输入消息...", "翻译目标：", "开始翻译", "翻译结果将在这里显示。", "输入要翻译的文本...", "复制原文", "复制译文", "关闭", "清空", "翻译中...", "翻译失败，请检查网络或更换翻译 API。", "请输入需要翻译的内容。", "正在翻译..." , "缓存条数"},
            new string[] { "Original chat size", "Language", "Translation API", "Live translate", "", "Translator", "Mention", "Auto close", "Send", "Sending...", "Enter message...", "Target: ", "Translate", "Translation will appear here.", "Enter text to translate...", "Copy source", "Copy translation", "Close", "Clear", "Translating...", "Translation failed. Check your connection or try another API.", "Enter some text to translate.", "Translating..." , "Cache limit"},
            new string[] { "Размер чата", "Язык", "API перевода", "Перевод чата", "", "Переводчик", "Упомянуть", "Автозакрытие", "Отправить", "Отправка...", "Введите сообщение...", "Перевод на: ", "Перевести", "Здесь появится перевод.", "Введите текст для перевода...", "Копировать оригинал", "Копировать перевод", "Закрыть", "Очистить", "Перевод...", "Ошибка перевода. Проверьте сеть или выберите другой API.", "Введите текст для перевода.", "Идёт перевод..." , "Лимит сообщений"},
            new string[] { "元のチャットサイズ", "言語", "翻訳 API", "リアルタイム翻訳", "", "翻訳ツール", "メンション", "自動で閉じる", "送信", "送信中...", "メッセージを入力...", "翻訳先：", "翻訳する", "ここに翻訳結果が表示されます。", "翻訳するテキストを入力...", "原文をコピー", "翻訳をコピー", "閉じる", "クリア", "翻訳中...", "翻訳に失敗しました。ネットワークを確認するか、別の API を試してください。", "翻訳するテキストを入力してください。", "翻訳しています..." , "キャッシュ件数"},
            new string[] { "기본 채팅 크기", "언어", "번역 API", "실시간 번역", "", "번역기", "멘션", "자동 닫기", "보내기", "전송 중...", "메시지 입력...", "번역 대상: ", "번역하기", "번역 결과가 여기에 표시됩니다.", "번역할 텍스트 입력...", "원문 복사", "번역문 복사", "닫기", "지우기", "번역 중...", "번역에 실패했습니다. 네트워크를 확인하거나 다른 API를 사용하세요.", "번역할 내용을 입력하세요.", "번역 중입니다..." , "캐시 개수"},
            new string[] { "Tamaño del chat original", "Idioma", "API de traducción", "Traducción en vivo", "", "Traductor", "Mencionar", "Cerrar automáticamente", "Enviar", "Enviando...", "Escribe un mensaje...", "Traducir a: ", "Traducir", "La traducción aparecerá aquí.", "Escribe el texto que quieres traducir...", "Copiar original", "Copiar traducción", "Cerrar", "Borrar", "Traduciendo...", "Error de traducción. Comprueba la conexión o prueba otra API.", "Escribe algo para traducir.", "Traduciendo..." , "Límite de caché"},
            new string[] { "Taille du chat d’origine", "Langue", "API de traduction", "Traduction en direct", "", "Traducteur", "Mentionner", "Fermeture auto", "Envoyer", "Envoi...", "Saisir un message...", "Traduire vers : ", "Traduire", "La traduction apparaîtra ici.", "Saisissez le texte à traduire...", "Copier l’original", "Copier la traduction", "Fermer", "Effacer", "Traduction en cours...", "Échec de la traduction. Vérifiez le réseau ou essayez une autre API.", "Saisissez un texte à traduire.", "Traduction en cours..." , "Limite du cache"},
            new string[] { "Originale Chatgröße", "Sprache", "Übersetzungs-API", "Live-Übersetzung", "", "Übersetzer", "Erwähnen", "Automatisch schließen", "Senden", "Wird gesendet...", "Nachricht eingeben...", "Zielsprache: ", "Übersetzen", "Die Übersetzung erscheint hier.", "Zu übersetzenden Text eingeben...", "Original kopieren", "Übersetzung kopieren", "Schließen", "Leeren", "Übersetze...", "Übersetzung fehlgeschlagen. Netzwerk prüfen oder andere API wählen.", "Gib einen Text zum Übersetzen ein.", "Übersetzung läuft..." , "Cache-Limit"},
            new string[] { "Tamanho do chat original", "Idioma", "API de tradução", "Tradução ao vivo", "", "Tradutor", "Mencionar", "Fechar automaticamente", "Enviar", "Enviando...", "Digite uma mensagem...", "Traduzir para: ", "Traduzir", "A tradução aparecerá aqui.", "Digite o texto para traduzir...", "Copiar original", "Copiar tradução", "Fechar", "Limpar", "Traduzindo...", "Falha na tradução. Verifique a rede ou tente outra API.", "Digite algo para traduzir.", "Traduzindo..." , "Limite de cache"},
            new string[] { "Dimensione chat originale", "Lingua", "API di traduzione", "Traduzione in tempo reale", "", "Traduttore", "Menziona", "Chiusura automatica", "Invia", "Invio...", "Scrivi un messaggio...", "Traduci in: ", "Traduci", "La traduzione apparirà qui.", "Inserisci il testo da tradurre...", "Copia originale", "Copia traduzione", "Chiudi", "Cancella", "Traduzione in corso...", "Traduzione non riuscita. Controlla la rete o prova un'altra API.", "Inserisci il testo da tradurre.", "Traduzione in corso..." , "Limite cache"},
            new string[] { "حجم الدردشة الأصلية", "اللغة", "واجهة الترجمة البرمجية", "ترجمة مباشرة", "", "المترجم", "إشارة", "إغلاق تلقائي", "إرسال", "جارٍ الإرسال...", "أدخل رسالة...", "الترجمة إلى: ", "ترجم", "ستظهر الترجمة هنا.", "أدخل النص المراد ترجمته...", "نسخ النص الأصلي", "نسخ الترجمة", "إغلاق", "مسح", "جارٍ الترجمة...", "فشلت الترجمة. تحقق من الشبكة أو جرّب واجهة أخرى.", "أدخل نصًا لترجمته.", "تتم الترجمة..." , "حد التخزين المؤقت"},
            new string[] { "मूल चैट आकार", "भाषा", "अनुवाद API", "लाइव अनुवाद", "", "अनुवादक", "उल्लेख", "अपने-आप बंद करें", "भेजें", "भेजा जा रहा है...", "संदेश लिखें...", "इस भाषा में: ", "अनुवाद करें", "अनुवाद यहाँ दिखाई देगा।", "अनुवाद के लिए पाठ लिखें...", "मूल पाठ कॉपी करें", "अनुवाद कॉपी करें", "बंद करें", "साफ़ करें", "अनुवाद हो रहा है...", "अनुवाद विफल। नेटवर्क जाँचें या दूसरा API आज़माएँ।", "अनुवाद के लिए कुछ पाठ लिखें।", "अनुवाद हो रहा है..." , "कैश सीमा"},
            new string[] { "Orijinal sohbet boyutu", "Dil", "Çeviri API'si", "Canlı çeviri", "", "Çevirmen", "Bahset", "Otomatik kapat", "Gönder", "Gönderiliyor...", "Mesaj yaz...", "Hedef: ", "Çevir", "Çeviri burada görünecek.", "Çevrilecek metni girin...", "Kaynağı kopyala", "Çeviriyi kopyala", "Kapat", "Temizle", "Çevriliyor...", "Çeviri başarısız. Ağınızı kontrol edin veya başka bir API deneyin.", "Çevrilecek bir metin girin.", "Çevriliyor..." , "Önbellek sınırı"},
            new string[] { "Kích thước trò chuyện gốc", "Ngôn ngữ", "API dịch", "Dịch trực tiếp", "", "Trình dịch", "Nhắc tên", "Tự động đóng", "Gửi", "Đang gửi...", "Nhập tin nhắn...", "Dịch sang: ", "Dịch", "Bản dịch sẽ xuất hiện ở đây.", "Nhập văn bản cần dịch...", "Sao chép bản gốc", "Sao chép bản dịch", "Đóng", "Xóa", "Đang dịch...", "Dịch thất bại. Hãy kiểm tra mạng hoặc thử API khác.", "Nhập nội dung cần dịch.", "Đang dịch..." , "Giới hạn bộ nhớ đệm"},
            new string[] { "ขนาดแชตเดิม", "ภาษา", "API แปลภาษา", "แปลแบบเรียลไทม์", "", "ตัวแปล", "กล่าวถึง", "ปิดอัตโนมัติ", "ส่ง", "กำลังส่ง...", "พิมพ์ข้อความ...", "แปลเป็น: ", "แปล", "คำแปลจะแสดงที่นี่", "ป้อนข้อความที่ต้องการแปล...", "คัดลอกต้นฉบับ", "คัดลอกคำแปล", "ปิด", "ล้าง", "กำลังแปล...", "แปลไม่สำเร็จ ตรวจสอบเครือข่ายหรือลองใช้ API อื่น", "ป้อนข้อความที่ต้องการแปล", "กำลังแปล..." , "ขีดจำกัดแคช"},
            new string[] { "Oryginalny rozmiar czatu", "Język", "API tłumaczenia", "Tłumaczenie na żywo", "", "Tłumacz", "Wspomnij", "Automatyczne zamykanie", "Wyślij", "Wysyłanie...", "Wpisz wiadomość...", "Język docelowy: ", "Tłumacz", "Tutaj pojawi się tłumaczenie.", "Wpisz tekst do przetłumaczenia...", "Kopiuj oryginał", "Kopiuj tłumaczenie", "Zamknij", "Wyczyść", "Tłumaczenie...", "Tłumaczenie nie powiodło się. Sprawdź sieć lub użyj innego API.", "Wpisz tekst do przetłumaczenia.", "Trwa tłumaczenie..." , "Limit pamięci podręcznej"},
            new string[] { "Oorspronkelijke chatgrootte", "Taal", "Vertaal-API", "Live vertalen", "", "Vertaler", "Vermelden", "Automatisch sluiten", "Verzenden", "Verzenden...", "Typ een bericht...", "Vertalen naar: ", "Vertalen", "De vertaling verschijnt hier.", "Voer tekst in om te vertalen...", "Bron kopiëren", "Vertaling kopiëren", "Sluiten", "Wissen", "Bezig met vertalen...", "Vertalen mislukt. Controleer je netwerk of probeer een andere API.", "Voer tekst in om te vertalen.", "Bezig met vertalen..." , "Cachelimiet"},
            new string[] { "Розмір оригінального чату", "Мова", "API перекладу", "Переклад наживо", "", "Перекладач", "Згадати", "Автозакриття", "Надіслати", "Надсилання...", "Введіть повідомлення...", "Перекласти: ", "Перекласти", "Тут з’явиться переклад.", "Введіть текст для перекладу...", "Копіювати оригінал", "Копіювати переклад", "Закрити", "Очистити", "Переклад...", "Не вдалося перекласти. Перевірте мережу або виберіть інший API.", "Введіть текст для перекладу.", "Триває переклад..." , "Ліміт кешу"},
            new string[] { "اندازه گفت‌وگوی اصلی", "زبان", "رابط ترجمه", "ترجمه زنده", "", "مترجم", "اشاره", "بستن خودکار", "ارسال", "در حال ارسال...", "پیام بنویسید...", "ترجمه به: ", "ترجمه", "ترجمه اینجا نمایش داده می‌شود.", "متن موردنظر برای ترجمه را وارد کنید...", "کپی متن اصلی", "کپی ترجمه", "بستن", "پاک کردن", "در حال ترجمه...", "ترجمه ناموفق بود. شبکه را بررسی کنید یا API دیگری را امتحان کنید.", "متنی برای ترجمه وارد کنید.", "در حال ترجمه..." , "محدودیت حافظهٔ پنهان"},
            new string[] { "גודל הצ'אט המקורי", "שפה", "ממשק תרגום", "תרגום בזמן אמת", "", "מתרגם", "אזכור", "סגירה אוטומטית", "שליחה", "שולח...", "הקלד הודעה...", "תרגם אל: ", "תרגם", "התרגום יופיע כאן.", "הקלד טקסט לתרגום...", "העתק מקור", "העתק תרגום", "סגור", "נקה", "מתרגם...", "התרגום נכשל. בדוק את הרשת או נסה API אחר.", "הקלד טקסט לתרגום.", "התרגום מתבצע..." , "מגבלת מטמון"},
            new string[] { "Αρχικό μέγεθος συνομιλίας", "Γλώσσα", "API μετάφρασης", "Ζωντανή μετάφραση", "", "Μεταφραστής", "Αναφορά", "Αυτόματο κλείσιμο", "Αποστολή", "Αποστολή...", "Πληκτρολογήστε μήνυμα...", "Μετάφραση σε: ", "Μετάφραση", "Η μετάφραση θα εμφανιστεί εδώ.", "Πληκτρολογήστε κείμενο για μετάφραση...", "Αντιγραφή αρχικού", "Αντιγραφή μετάφρασης", "Κλείσιμο", "Εκκαθάριση", "Γίνεται μετάφραση...", "Η μετάφραση απέτυχε. Ελέγξτε το δίκτυο ή δοκιμάστε άλλο API.", "Πληκτρολογήστε κείμενο για μετάφραση.", "Γίνεται μετάφραση..." , "Όριο προσωρινής μνήμης"},
            new string[] { "Ursprunglig chattstorlek", "Språk", "Översättnings-API", "Direktöversättning", "", "Översättare", "Nämn", "Stäng automatiskt", "Skicka", "Skickar...", "Skriv ett meddelande...", "Översätt till: ", "Översätt", "Översättningen visas här.", "Ange text att översätta...", "Kopiera original", "Kopiera översättning", "Stäng", "Rensa", "Översätter...", "Översättningen misslyckades. Kontrollera nätverket eller prova ett annat API.", "Ange text att översätta.", "Översätter..." , "Cachegräns"},
            new string[] { "Původní velikost chatu", "Jazyk", "Překladové API", "Živý překlad", "", "Překladač", "Zmínit", "Automaticky zavřít", "Odeslat", "Odesílání...", "Napište zprávu...", "Přeložit do: ", "Přeložit", "Překlad se zobrazí zde.", "Zadejte text k překladu...", "Kopírovat originál", "Kopírovat překlad", "Zavřít", "Vymazat", "Probíhá překlad...", "Překlad se nezdařil. Zkontrolujte síť nebo zkuste jiné API.", "Zadejte text k překladu.", "Probíhá překlad..." , "Limit mezipaměti"},
            new string[] { "Dimensiunea chatului original", "Limbă", "API de traducere", "Traducere live", "", "Traducător", "Menționează", "Închidere automată", "Trimite", "Se trimite...", "Introdu un mesaj...", "Tradu în: ", "Tradu", "Traducerea va apărea aici.", "Introdu textul de tradus...", "Copiază originalul", "Copiază traducerea", "Închide", "Șterge", "Se traduce...", "Traducerea a eșuat. Verifică rețeaua sau încearcă alt API.", "Introdu text pentru traducere.", "Se traduce..." , "Limită cache"},
            new string[] { "Eredeti csevegés mérete", "Nyelv", "Fordítási API", "Élő fordítás", "", "Fordító", "Megemlítés", "Automatikus bezárás", "Küldés", "Küldés...", "Üzenet írása...", "Cél: ", "Fordítás", "A fordítás itt jelenik meg.", "Írd be a lefordítandó szöveget...", "Eredeti másolása", "Fordítás másolása", "Bezárás", "Törlés", "Fordítás folyamatban...", "A fordítás nem sikerült. Ellenőrizd a hálózatot, vagy próbálj másik API-t.", "Írj be szöveget a fordításhoz.", "Fordítás folyamatban..." , "Gyorsítótár korlát"},
            new string[] { "Ukuran obrolan asli", "Bahasa", "API terjemahan", "Terjemahan langsung", "", "Penerjemah", "Sebut", "Tutup otomatis", "Kirim", "Mengirim...", "Tulis pesan...", "Terjemahkan ke: ", "Terjemahkan", "Hasil terjemahan akan muncul di sini.", "Masukkan teks untuk diterjemahkan...", "Salin sumber", "Salin terjemahan", "Tutup", "Hapus", "Menerjemahkan...", "Terjemahan gagal. Periksa jaringan atau coba API lain.", "Masukkan teks yang ingin diterjemahkan.", "Sedang menerjemahkan..." , "Batas cache"},
            new string[] { "Saiz sembang asal", "Bahasa", "API terjemahan", "Terjemahan langsung", "", "Penterjemah", "Sebut", "Tutup automatik", "Hantar", "Menghantar...", "Taip mesej...", "Terjemah ke: ", "Terjemah", "Terjemahan akan dipaparkan di sini.", "Masukkan teks untuk diterjemah...", "Salin sumber", "Salin terjemahan", "Tutup", "Kosongkan", "Menterjemah...", "Terjemahan gagal. Semak rangkaian atau cuba API lain.", "Masukkan teks untuk diterjemah.", "Sedang menterjemah..." , "Had cache"},
            new string[] { "Laki ng orihinal na chat", "Wika", "API ng pagsasalin", "Live na pagsasalin", "", "Tagasalin", "Banggitin", "Awtomatikong isara", "Ipadala", "Ipinapadala...", "Mag-type ng mensahe...", "Isalin sa: ", "Isalin", "Dito lalabas ang salin.", "Ilagay ang tekstong isasalin...", "Kopyahin ang orihinal", "Kopyahin ang salin", "Isara", "I-clear", "Isinasalin...", "Nabigo ang pagsasalin. Suriin ang koneksyon o sumubok ng ibang API.", "Maglagay ng tekstong isasalin.", "Isinasalin..." , "Limit ng cache"},
        };

        private readonly Dictionary<string, string> _transCache = new Dictionary<string, string>();
        private readonly HashSet<string> _pendingTrans = new HashSet<string>();
        private readonly Dictionary<string, List<ChatLine>> _waitingLines = new Dictionary<string, List<ChatLine>>();
        private readonly Dictionary<string, float> _recentMessages = new Dictionary<string, float>();
        private readonly Queue<TranslationTask> _transQueue = new Queue<TranslationTask>();
        private bool _isTranslating = false;
        private int _chatResetGeneration = 0;

        private bool _isOpen;

        private bool _autoClose = true;
        private bool _suppressLimitSync = false;
        private NetInputControl _localNetInput;
        private CursorLockMode _prevLock;
        private bool _prevVisible;

        // ===== 反射访问原版 NetChat / NetUI_ChatItem =====
        private static FieldInfo _chatScaleField;
        private bool _chatScaleFieldResolved;
        private static FieldInfo _chatItemsField;
        private static FieldInfo _chatItemMsgField;
        private static FieldInfo _chatItemNickNameField;
        private static FieldInfo _chatItemTxtField;
        private static FieldInfo _chatItemNickNameProField;
        private static FieldInfo _chatItemTxtProField;
        private static FieldInfo _chatItemUsedField;
        private static bool _chatItemFieldsResolved;

        private static MethodInfo _canVisibleMethod;
        private static FieldInfo _nowTypingField;
        private static FieldInfo _messagesField;
        private static MethodInfo _upTxtsMethod;
        private static MethodInfo _getFirstUserMethod;
        private static bool _getFirstUserResolved;
        private static object _cachedShowGui;
        private static bool _showGuiResolved;
        private static bool _menuEscResolved;
        private static FieldInfo _menuEscField;
        private static PropertyInfo _menuEscProp;

        void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);

            _font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei", "SimHei", "Arial Unicode MS", "Arial" }, 20);
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            _canVisibleMethod = AccessTools.Method(typeof(NetChat), "canVisibleOnGUI");
            _nowTypingField = AccessTools.Field(typeof(NetChat), "nowTyping");
            _messagesField = AccessTools.Field(typeof(NetChat), "mesagess");
            _upTxtsMethod = AccessTools.Method(typeof(NetChat), "UpTxts");

            _chatMaxLen = GetChatMaxLenSafe();
            InitTranslationPrefs();

            _roundSprite = CreateRoundedSprite(32, 8, false);
            _roundOutlineSprite = CreateRoundedSprite(32, 8, true);
            _circleSprite = CreateCircleSprite(64);
            _loadingArcSprite = CreateLoadingArcSprite(64, 8f, 270f);
            _switchOnSprite = CreateSwitchSprite(120, 64, true);
            _switchOffSprite = CreateSwitchSprite(120, 64, false);

            BuildUI();
            RefreshTranslateButtonLabels();
            _uiRoot.SetActive(false);

        }

        void InitTranslationPrefs()
        {
            _realtimeTranslate = PlayerPrefs.GetInt(REALTIME_PREF_KEY, 1) == 1;
            _autoClose = PlayerPrefs.GetInt(AUTO_CLOSE_PREF_KEY, 1) == 1;
            int systemLanguageIndex = DetectSystemLanguageIndex();
            _receiveLangIndex = PlayerPrefs.HasKey(RECV_PREF_KEY)
                ? PlayerPrefs.GetInt(RECV_PREF_KEY, systemLanguageIndex)
                : systemLanguageIndex;
            _currentApiIndex = PlayerPrefs.GetInt(API_PREF_KEY, 0);
            _maxCacheMessages = PlayerPrefs.GetInt(CACHE_LIMIT_PREF_KEY, DefaultMaxCacheMessages);
            if (_maxCacheMessages != 1000 && _maxCacheMessages != 750 && _maxCacheMessages != 500 &&
                _maxCacheMessages != 250 && _maxCacheMessages != 150)
                _maxCacheMessages = DefaultMaxCacheMessages;
            _translatorTargetLangIndex = PlayerPrefs.HasKey(MANUAL_TRANSLATOR_LANG_PREF_KEY)
                ? PlayerPrefs.GetInt(MANUAL_TRANSLATOR_LANG_PREF_KEY, systemLanguageIndex)
                : systemLanguageIndex;

            if (!PlayerPrefs.HasKey(RECV_PREF_KEY))
                PlayerPrefs.SetInt(RECV_PREF_KEY, _receiveLangIndex);
            if (!PlayerPrefs.HasKey(MANUAL_TRANSLATOR_LANG_PREF_KEY))
                PlayerPrefs.SetInt(MANUAL_TRANSLATOR_LANG_PREF_KEY, _translatorTargetLangIndex);
            PlayerPrefs.Save();

            if (_translatorTargetLangIndex < 0 || _translatorTargetLangIndex >= _supportedLanguages.Count)
                _translatorTargetLangIndex = 0;
            if (_receiveLangIndex < 0 || _receiveLangIndex >= _supportedLanguages.Count)
                _receiveLangIndex = 0;
            if (_currentApiIndex < 0 || _currentApiIndex >= _apiNames.Length)
                _currentApiIndex = 0;
            PlayerPrefs.SetInt(CACHE_LIMIT_PREF_KEY, _maxCacheMessages);
            PlayerPrefs.Save();
        }

        void Update()
        {
            UpdateLocalNetInput();
            EnsureEventSystem();

            if (!_chatSizeSyncedOnce && NetChat.me != null && NetChat.me.sizePanel != null)
                SyncChatSizeSlider();

            if (!_isTranslating && _transQueue.Count > 0)
            {
                var task = _transQueue.Dequeue();
                StartCoroutine(CoTranslateTask(task));
            }

            bool can = CanShow();
            if (_isOpen && !can)
                CloseChat();

            if (_isOpen)
            {
                if (!_sendFeedbackRunning)
                {
                    bool escDown = false;
                    InputHooks.AllowUIEscapeRead = true;
                    try
                    {
                        escDown = Input.GetKeyDown(KeyCode.Escape);
                    }
                    finally
                    {
                        InputHooks.AllowUIEscapeRead = false;
                    }

                    if (escDown)
                    {
                        CloseChat();
                    }
                    else
                    {
                        bool returnDown = false;
                        InputHooks.AllowUIReturnRead = true;
                        try
                        {
                            returnDown = Input.GetKeyDown(KeyCode.Return) ||
                                         Input.GetKeyDown(KeyCode.KeypadEnter);
                        }
                        finally
                        {
                            InputHooks.AllowUIReturnRead = false;
                        }

                        if (returnDown)
                        {
                            Send();
                            if (_autoClose) CloseChat();
                            else _inputField.ActivateInputField();
                        }
                    }
                }
            }

            if (_uiRoot.activeSelf != _isOpen)
                _uiRoot.SetActive(_isOpen);
        }

        // ================= 核心逻辑 =================

        public bool IsNowTyping()
        {
            if (_nowTypingField == null) return false;
            try { return (bool)_nowTypingField.GetValue(null); }
            catch { return false; }
        }

        public void SetNowTyping(bool v)
        {
            if (_nowTypingField == null) return;
            try { _nowTypingField.SetValue(null, v); }
            catch { }
        }

        public void SyncOriginalHiddenState()
        {
            if (NetChat.me != null && NetChat.me.root != null && NetChat.me.root.gameObject.activeSelf)
                NetChat.me.root.gameObject.SetActive(false);
            SetNowTyping(true);
        }

        public void OpenChat()
        {
            SetNowTyping(false);
            SyncChatSizeSlider();
            ResetSendButtonState();

            _isOpen = true;
            _uiRoot.SetActive(true);

            if (NetChat.me != null && NetChat.me.root != null)
                NetChat.me.root.gameObject.SetActive(false);

            PreloadFromOriginal();

            _prevLock = Cursor.lockState;
            _prevVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            SetNowTyping(true);

            _suppressLimitSync = true;
            if (_prefixInput != null) _prefixInput.text = "";
            _inputField.text = "";
            _inputField.characterLimit = _chatMaxLen;
            _suppressLimitSync = false;

            // 消息行在收到消息时就创建并保留；打开窗口只补齐缺失行，不重建已有行。
            RefreshMessages();

            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(_inputField.gameObject);
            _inputField.ActivateInputField();

            // 对未翻译的消息重试入队（旧消息可能之前超时/失败过，打开聊天时给一次重试机会）
            if (_realtimeTranslate)
            {
                foreach (var line in _allLines)
                {
                    if (line == null) continue;
                    if (line.IsTranslated && !string.IsNullOrEmpty(line.TranslatedMessage)) continue;
                    if (line.IsTranslating) continue;
                    EnqueueTranslation(line, true);   // bypass recent guard
                }
            }

            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(_inputField.gameObject);
            _inputField.ActivateInputField();
        }

        public void CloseChat()
        {
            if (!_isOpen) return;

            EscHooks.JustClosedFrame = Time.frameCount;

            if (_sendFeedbackCo != null)
            {
                StopCoroutine(_sendFeedbackCo);
                _sendFeedbackCo = null;
            }
            ResetSendButtonState();

            _isOpen = false;
            _uiRoot.SetActive(false);
            SetNowTyping(false);

            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
            _inputField.DeactivateInputField();

            Cursor.lockState = _prevLock;
            Cursor.visible = _prevVisible;

            if (NetChat.me != null)
            {
                if (NetChat.me.root != null)
                    NetChat.me.root.gameObject.SetActive(CanShow());
                try { _upTxtsMethod?.Invoke(NetChat.me, null); } catch { }
                if (NetChat.me != null)
                {
                    if (NetChat.me.root != null)
                        NetChat.me.root.gameObject.SetActive(CanShow());
                    try { _upTxtsMethod?.Invoke(NetChat.me, null); } catch { }
                }

                // 关闭新 UI 后立刻让原版这 9 条同步当前翻译状态
                RefreshOriginalChatItems();   // ← 新增
            }
        }

        void PreloadFromOriginal()
        {
            try
            {
                if (NetChat.me == null || _messagesField == null) return;
                var list = _messagesField.GetValue(NetChat.me) as IList;
                if (list == null) return;

                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var msg = (NetChat.ChatMessageStruct)list[i];
                    PushMessage(msg, false);
                }
            }
            catch { }
        }

        void Send()
        {
            string prefix = _prefixInput != null ? _prefixInput.text : "";
            string body = _inputField != null ? _inputField.text : "";
            string text = prefix + body;

            if (string.IsNullOrWhiteSpace(text)) return;
            if (text.Length > _chatMaxLen) text = text.Substring(0, _chatMaxLen);

            try
            {
                var first = GetFirstUserSafe();
                if (first != null && first.netInput != null)
                    first.netInput.CallCmd_AddMessage(text);
            }
            catch (Exception e)
            {
                Debug.LogError("NewChat send failed: " + e);
            }

            _suppressLimitSync = true;
            if (_prefixInput != null) _prefixInput.text = "";
            _inputField.text = "";
            _inputField.characterLimit = _chatMaxLen;
            _suppressLimitSync = false;
        }

        void OnPrefixChanged(string v)
        {
            if (_suppressLimitSync) return;
            _suppressLimitSync = true;

            if (v != null && v.Length > _chatMaxLen)
            {
                v = v.Substring(0, _chatMaxLen);
                _prefixInput.text = v;
            }

            int remain = Mathf.Max(0, _chatMaxLen - (v != null ? v.Length : 0));
            _inputField.characterLimit = remain;
            if (_inputField.text != null && _inputField.text.Length > remain)
                _inputField.text = _inputField.text.Substring(0, remain);

            _suppressLimitSync = false;
        }

        void OnBodyChanged(string v)
        {
            if (_suppressLimitSync) return;
            int prefixLen = _prefixInput != null && _prefixInput.text != null ? _prefixInput.text.Length : 0;
            int remain = Mathf.Max(0, _chatMaxLen - prefixLen);

            if (_inputField.characterLimit != remain)
                _inputField.characterLimit = remain;

            if (v != null && v.Length > remain)
            {
                _suppressLimitSync = true;
                _inputField.text = v.Substring(0, remain);
                _suppressLimitSync = false;
            }
        }

        void OnPlayerNameClicked(string nick)
        {
            if (string.IsNullOrEmpty(nick) || _prefixInput == null || _inputField == null) return;

            string mention = "@" + nick + "¦ ";
            if (mention.Length > _chatMaxLen)
                mention = mention.Substring(0, _chatMaxLen);

            _suppressLimitSync = true;
            _prefixInput.text = mention;

            int remain = Mathf.Max(0, _chatMaxLen - mention.Length);
            _inputField.characterLimit = remain;
            if (_inputField.text != null && _inputField.text.Length > remain)
                _inputField.text = _inputField.text.Substring(0, remain);
            _suppressLimitSync = false;

            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(_inputField.gameObject);
            _inputField.ActivateInputField();
        }

        public void PushMessage(NetChat.ChatMessageStruct msg, bool refresh = true)
        {
            if (string.IsNullOrEmpty(msg.message)) return;
            if (msg.ID != 0)
            {
                if (_seenIds.Contains(msg.ID)) return;
                _seenIds.Add(msg.ID);
            }

            string localNick = _localNetInput != null ? _localNetInput.nikName : null;
            bool isSelf = _localNetInput != null &&
                          msg.netInput != null &&
                          msg.netInput == _localNetInput.gameObject;
            bool mention = !string.IsNullOrEmpty(localNick) &&
                           msg.message.IndexOf("@" + localNick, StringComparison.OrdinalIgnoreCase) >= 0;

            Color c = msg.color;
            if (c.a < 0.1f || (c.r + c.g + c.b) < 0.25f) c = Color.white;

            var line = new ChatLine
            {
                Id = msg.ID,
                Nick = msg.nikName,
                Message = msg.message,
                DisplayMessage = msg.message,
                Color = c,
                Time = DateTime.Now,
                IsSelf = isSelf,
                IsMentionSelf = mention
            };

            _allLines.Add(line);
            TrimCache();

            if (_realtimeTranslate)
                EnqueueTranslation(line);

            // 持久化行：无论聊天窗口是否打开，新消息进入缓存时都创建对应 UI 行。
            // 关闭窗口只会隐藏 _uiRoot，不会销毁这些 Row。
            if (_messageContent != null)
                AddRow(line);

            // 预加载历史消息时只创建行，不立即反复重建布局。
            if (!refresh || !_isOpen || _messageContent == null) return;

            bool auto = _scrollRect != null && _scrollRect.verticalNormalizedPosition < 0.08f;
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_messageContent);
            if (auto && _scrollRect != null) _scrollRect.verticalNormalizedPosition = 0f;
        }

        void TrimCache()
        {
            while (_allLines.Count > _maxCacheMessages)
            {
                var old = _allLines[0];
                _allLines.RemoveAt(0);
                if (old.Id != 0) _seenIds.Remove(old.Id);
                if (old.Row != null)
                {
                    old.Row.transform.SetParent(null, false);
                    Destroy(old.Row);
                }
            }
        }

        void RefreshMessages()
        {
            if (_messageContent == null) return;

            // 只补建尚未创建的消息行。绝不销毁已有 Row，因此重复打开窗口不会整批重载。
            foreach (var line in _allLines)
            {
                if (line != null && line.Row == null)
                    AddRow(line);
            }

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_messageContent);
            if (_scrollRect != null) _scrollRect.verticalNormalizedPosition = 0f;
        }

        void AddRow(ChatLine line)
        {
            var row = new GameObject("Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            row.transform.SetParent(_messageContent, false);

            var h = row.GetComponent<HorizontalLayoutGroup>();
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            h.childAlignment = TextAnchor.UpperLeft;
            h.spacing = 8f;
            h.padding = new RectOffset(0, 0, 2, 2);

            var csf = row.GetComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

            var mainText = CreateText(row.transform, "Main", 30, Color.white, TextAnchor.UpperLeft);
            mainText.supportRichText = true;
            string body = string.IsNullOrEmpty(line.DisplayMessage) ? line.Message : line.DisplayMessage;
            string hex = ColorUtility.ToHtmlStringRGB(line.Color);
            mainText.text = $"<color=#{hex}>{line.Nick}</color> {body}";
            mainText.horizontalOverflow = HorizontalWrapMode.Wrap;
            mainText.verticalOverflow = VerticalWrapMode.Overflow;
            mainText.resizeTextForBestFit = false;

            var mainLe = mainText.gameObject.AddComponent<LayoutElement>();
            mainLe.minWidth = 0f;
            mainLe.preferredWidth = 0f;
            mainLe.flexibleWidth = 1f;

            var timeText = CreateText(row.transform, "Time", 20,
                new Color(0.78f, 0.78f, 0.78f, 0.85f), TextAnchor.UpperRight);
            timeText.text = line.Time.ToString("HH:mm");
            timeText.horizontalOverflow = HorizontalWrapMode.Overflow;
            timeText.verticalOverflow = VerticalWrapMode.Overflow;
            var timeLe = timeText.gameObject.AddComponent<LayoutElement>();
            timeLe.preferredWidth = 64f;
            timeLe.minWidth = 64f;
            timeLe.flexibleWidth = 0f;

            if (!string.IsNullOrEmpty(line.Nick))
            {
                var clickGo = new GameObject("NickClick", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
                clickGo.transform.SetParent(row.transform, false);
                clickGo.transform.SetAsFirstSibling();

                var le = clickGo.GetComponent<LayoutElement>();
                le.ignoreLayout = true;

                var img = clickGo.GetComponent<Image>();
                img.color = new Color(0, 0, 0, 0.001f);
                img.raycastTarget = true;

                var btn = clickGo.GetComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.targetGraphic = img;

                string captureNick = line.Nick;
                btn.onClick.AddListener(() => OnPlayerNameClicked(captureNick));

                float nickW = CalcNickWidth(mainText, line.Nick, hex);
                var clickRt = clickGo.GetComponent<RectTransform>();
                clickRt.anchorMin = clickRt.anchorMax = new Vector2(0, 1);
                clickRt.pivot = new Vector2(0, 1);
                clickRt.anchoredPosition = new Vector2(0f, -2f);
                clickRt.sizeDelta = new Vector2(nickW + 4f, 38f);
            }

            line.Row = row;
        }

        float CalcNickWidth(Text mainText, string nick, string hex)
        {
            if (mainText == null || string.IsNullOrEmpty(nick)) return 60f;
            try
            {
                TextGenerator gen = new TextGenerator();
                TextGenerationSettings gs = mainText.GetGenerationSettings(new Vector2(1000f, 100f));
                gs.scaleFactor = 1f;
                float w = gen.GetPreferredWidth($"<color=#{hex}>{nick}</color>", gs);
                return Mathf.Clamp(w, 20f, 400f);
            }
            catch
            {
                return Mathf.Clamp(nick.Length * 18.5f, 28f, 360f);
            }
        }

        void UpdateRow(ChatLine line, bool refreshLayout = true)
        {
            if (line == null || line.Row == null) return;
            var mainTf = line.Row.transform.Find("Main");
            if (mainTf == null) return;
            var mainText = mainTf.GetComponent<Text>();
            if (mainText == null) return;

            string body = string.IsNullOrEmpty(line.DisplayMessage) ? line.Message : line.DisplayMessage;
            string hex = ColorUtility.ToHtmlStringRGB(line.Color);
            mainText.text = $"<color=#{hex}>{line.Nick}</color> {body}";

            if (refreshLayout && _isOpen)
            {
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(_messageContent);
            }
        }

        void ToggleAutoClose()
        {
            _autoClose = !_autoClose;
            PlayerPrefs.SetInt(AUTO_CLOSE_PREF_KEY, _autoClose ? 1 : 0);
            PlayerPrefs.Save();
            RefreshTranslateButtonLabels();
        }

        // 清理当前插件聊天会话的数据，再从游戏原版 NetChat 重新载入当前服务器消息。
        void InitializeChat()
        {
            _chatResetGeneration++;
            _transQueue.Clear();
            _pendingTrans.Clear();
            _waitingLines.Clear();
            _recentMessages.Clear();
            _seenIds.Clear();
            _allLines.Clear();

            if (_messageContent != null)
            {
                while (_messageContent.childCount > 0)
                {
                    Transform child = _messageContent.GetChild(0);
                    child.SetParent(null, false);
                    Destroy(child.gameObject);
                }
            }

            UpdateLocalNetInput();
            if (NetChat.me != null)
            {
                try { _upTxtsMethod?.Invoke(NetChat.me, null); } catch { }
                PreloadFromOriginal();
            }

            if (_isOpen)
                RefreshMessages();
        }

        void UpdateLocalNetInput()
        {
            try
            {
                var first = GetFirstUserSafe();
                _localNetInput = first != null ? first.netInput : null;
            }
            catch { _localNetInput = null; }
        }

        public bool CanShow()
        {
            if (NetChat.me == null) return false;
            if (!IsShowGuiVisible()) return false;
            if (_canVisibleMethod == null) return false;
            try { return (bool)_canVisibleMethod.Invoke(null, null); }
            catch { return false; }
        }

        static InputControl GetFirstUserSafe()
        {
            if (!_getFirstUserResolved)
            {
                _getFirstUserResolved = true;
                try { _getFirstUserMethod = AccessTools.Method(typeof(InputControl), "GetFirstUser"); }
                catch { }
            }
            if (_getFirstUserMethod == null) return null;
            try { return _getFirstUserMethod.Invoke(null, null) as InputControl; }
            catch { return null; }
        }

        static object GetMemberValue(Type type, object instance, string name)
        {
            var f = AccessTools.Field(type, name);
            if (f != null) return f.GetValue(instance);
            var p = AccessTools.Property(type, name);
            if (p != null) return p.GetValue(instance, null);
            return null;
        }

        static bool IsShowGuiVisible()
        {
            if (!_showGuiResolved)
            {
                _showGuiResolved = true;
                try
                {
                    object userObj = GetMemberValue(typeof(SettingsValues), null, "User");
                    if (userObj != null)
                        _cachedShowGui = GetMemberValue(userObj.GetType(), userObj, "ShowGui");
                }
                catch { }
            }
            if (_cachedShowGui == null) return true;
            try
            {
                var v = GetMemberValue(_cachedShowGui.GetType(), _cachedShowGui, "isVisibleGui");
                if (v is bool b) return b;
            }
            catch { }
            return true;
        }

        public bool IsMenuEscActive()
        {
            try
            {
                if (!_menuEscResolved)
                {
                    _menuEscResolved = true;
                    _menuEscField = AccessTools.Field(typeof(MenuEsc), "me");
                    if (_menuEscField == null)
                        _menuEscProp = AccessTools.Property(typeof(MenuEsc), "me");
                }
                object v = _menuEscField != null
                    ? _menuEscField.GetValue(null)
                    : _menuEscProp?.GetValue(null, null);
                if (v == null) return false;
                if (v is bool b) return b;
                if (v is UnityEngine.Object uo) return uo != null;
                return true;
            }
            catch { return false; }
        }

        public bool IsCursorIgnoreAllPressed()
        {
            try
            {
                var t = AccessTools.TypeByName("hCursor");
                if (t == null) return false;
                var f = AccessTools.Field(t, "isIgnoreAllPressed");
                if (f != null) return (bool)f.GetValue(null);
                var p = AccessTools.Property(t, "isIgnoreAllPressed");
                if (p != null) return (bool)p.GetValue(null, null);
            }
            catch { }
            return false;
        }

        public bool IsNeedDisableUI()
        {
            try
            {
                var t = AccessTools.TypeByName("DisableGameUI");
                if (t == null) return false;
                var f = AccessTools.Field(t, "isNeedDisable");
                if (f != null) return (bool)f.GetValue(null);
                var p = AccessTools.Property(t, "isNeedDisable");
                if (p != null) return (bool)p.GetValue(null, null);
            }
            catch { }
            return false;
        }

        static int GetChatMaxLenSafe()
        {
            try
            {
                var t = Type.GetType("UnityEngine.RemoteSettings, UnityEngine.UnityConnectModule")
                        ?? AccessTools.TypeByName("UnityEngine.RemoteSettings");
                if (t != null)
                {
                    var m = AccessTools.Method(t, "GetInt", new[] { typeof(string), typeof(int) });
                    if (m != null)
                    {
                        var res = m.Invoke(null, new object[] { "ChatMaxLen", 60 });
                        if (res is int i) return i;
                    }
                }
            }
            catch { }
            return 60;
        }

        void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            DontDestroyOnLoad(es);
        }

        // ================= 反射访问原版 NetUI_ChatItem / NetChat =================

        void ResolveChatItemFields()
        {
            if (_chatItemFieldsResolved) return;
            _chatItemFieldsResolved = true;
            _chatItemsField = AccessTools.Field(typeof(NetChat), "txts");
            _chatItemMsgField = AccessTools.Field(typeof(NetUI_ChatItem), "msg");
            _chatItemNickNameField = AccessTools.Field(typeof(NetUI_ChatItem), "nikName");
            _chatItemTxtField = AccessTools.Field(typeof(NetUI_ChatItem), "txt");
            _chatItemNickNameProField = AccessTools.Field(typeof(NetUI_ChatItem), "nikNamePro");
            _chatItemTxtProField = AccessTools.Field(typeof(NetUI_ChatItem), "txtPro");
            _chatItemUsedField = AccessTools.Field(typeof(NetUI_ChatItem), "markAsUsed");   // ← 新增这一行
        }


        ChatLine FindLineById(uint id)
        {
            if (id == 0) return null;
            for (int i = _allLines.Count - 1; i >= 0; i--)
                if (_allLines[i].Id == id) return _allLines[i];
            return null;
        }

        // 在 NetUI_ChatItem.SetMsg 之后由 ChatHooks.PostfixSetMsg 调用。
        // 实时翻译开着且有译文时：把 message 那一侧切到 TMP 显示译文，避免游戏原生字体不支持中文/其他字符导致口口口。
        // 实时翻译关着时不干预（原版 SetMsg 已经用原文渲染了）。

        // 动态翻译字体：走 OS 字体，覆盖中文/西里尔/日韩等所有语言，避免 TMP 缺字形变口口口
        private static Font _translationDynamicFont;
        private static Font GetTranslationDynamicFont()
        {
            if (_translationDynamicFont != null) return _translationDynamicFont;
            _translationDynamicFont = Font.CreateDynamicFontFromOSFont(
                new[]
                {
                    "Microsoft YaHei", "SimHei", "SimSun",
                    "Arial Unicode MS", "Segoe UI", "Tahoma",
                    "Malgun Gothic", "Yu Gothic",
                    "Arial"
                }, 20);
            if (_translationDynamicFont == null)
                _translationDynamicFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return _translationDynamicFont;
        }

        private static void SetTmpEnabled(object tmp, bool enabled)
        {
            if (tmp == null) return;
            if (tmp is Behaviour b)
            {
                b.enabled = enabled;
                return;
            }
            try
            {
                var p = tmp.GetType().GetProperty("enabled", BindingFlags.Public | BindingFlags.Instance);
                if (p != null && p.CanWrite) p.SetValue(tmp, enabled, null);
            }
            catch { }
        }

        static void SyncPositionFromTmpToText(object tmp, Text text)
        {
            if (tmp == null || text == null) return;
            try
            {
                var rtProp = tmp.GetType().GetProperty("rectTransform", BindingFlags.Public | BindingFlags.Instance);
                var rt = rtProp?.GetValue(tmp, null) as RectTransform;
                if (rt != null)
                    text.rectTransform.anchoredPosition = rt.anchoredPosition;
            }
            catch { }
        }

        public void ApplyTranslationToOriginalItem(NetUI_ChatItem item)
        {
            if (item == null || NetChat.me == null) return;

            // 实时翻译关闭：什么都不动。SetMsg 已经用原文重新渲染了。
            if (!_realtimeTranslate) return;

            ResolveChatItemFields();
            if (_chatItemMsgField == null) return;

            NetChat.ChatMessageStruct msg;
            try { msg = (NetChat.ChatMessageStruct)_chatItemMsgField.GetValue(item); }
            catch { return; }
            if (msg.ID == 0) return;

            ChatLine line = FindLineById(msg.ID);
            if (line == null || string.IsNullOrEmpty(line.TranslatedMessage)) return;

            string translated = line.TranslatedMessage;
            if (translated == msg.message) return;

            var rightText = _chatItemTxtField?.GetValue(item) as UnityEngine.UI.Text;
            var rightTmp = _chatItemTxtProField?.GetValue(item);
            var leftText = _chatItemNickNameField?.GetValue(item) as UnityEngine.UI.Text;
            var leftTmp = _chatItemNickNameProField?.GetValue(item);
            if (rightText == null || rightTmp == null || leftText == null || leftTmp == null) return;

            bool isNikLeft = NetChat.me.isNikLeft;
            Font dynamicFont = GetTranslationDynamicFont();

            if (isNikLeft)
            {
                // 昵称在左，消息在右
                // 原文走 TMP 时 rightText 的 anchoredPosition 没有更新，必须先把 TMP 的位置同步过来，否则会压在昵称上。
                SyncPositionFromTmpToText(rightTmp, rightText);

                rightText.font = dynamicFont;
                rightText.text = translated;
                rightText.enabled = true;
                SetTmpEnabled(rightTmp, false);
            }
            else
            {
                // 消息在左，昵称在右
                SyncPositionFromTmpToText(leftTmp, leftText);

                leftText.font = dynamicFont;
                leftText.text = translated;
                leftText.enabled = true;
                SetTmpEnabled(leftTmp, false);
            }
        }
        // 翻译完成后刷新对应的原版 ChatItem。
        public void RefreshOriginalChatItem(uint msgId)
        {
            if (NetChat.me == null || msgId == 0) return;
            ResolveChatItemFields();
            if (_chatItemsField == null || _chatItemMsgField == null) return;

            Array items;
            try { items = _chatItemsField.GetValue(NetChat.me) as Array; }
            catch { return; }
            if (items == null) return;

            for (int i = 0; i < items.Length; i++)
            {
                var ci = items.GetValue(i) as NetUI_ChatItem;
                if (ci == null) continue;

                // 不用 activeInHierarchy：新 UI 打开时原版 root 被 SetActive(false)，
                // 全部会被跳过。改用原版自己的 markAsUsed 标记。
                bool used = true;
                if (_chatItemUsedField != null)
                {
                    try { used = (bool)_chatItemUsedField.GetValue(ci); }
                    catch { }
                }
                if (!used) continue;

                NetChat.ChatMessageStruct msg;
                try { msg = (NetChat.ChatMessageStruct)_chatItemMsgField.GetValue(ci); }
                catch { continue; }
                if (msg.ID == msgId)
                {
                    ApplyTranslationToOriginalItem(ci);
                    return;
                }
            }
        }

        public void RefreshOriginalChatItems()
        {
            if (NetChat.me == null) return;
            ResolveChatItemFields();
            if (_chatItemsField == null || _chatItemMsgField == null) return;

            Array items;
            try { items = _chatItemsField.GetValue(NetChat.me) as Array; }
            catch { return; }
            if (items == null) return;

            var setMsgMethod = AccessTools.Method(typeof(NetUI_ChatItem), "SetMsg");
            if (setMsgMethod == null) return;

            for (int i = 0; i < items.Length; i++)
            {
                var ci = items.GetValue(i) as NetUI_ChatItem;
                if (ci == null) continue;

                bool used = false;
                if (_chatItemUsedField != null)
                {
                    try { used = (bool)_chatItemUsedField.GetValue(ci); }
                    catch { }
                }
                if (!used) continue;

                NetChat.ChatMessageStruct msg;
                try { msg = (NetChat.ChatMessageStruct)_chatItemMsgField.GetValue(ci); }
                catch { continue; }
                if (msg.ID == 0) continue;

                try { setMsgMethod.Invoke(ci, new object[] { msg }); }
                catch { }
            }
        }

        // ================= 翻译按钮 =================

        int DetectSystemLanguageIndex()
        {
            string culture = "";
            try { culture = CultureInfo.CurrentUICulture.Name; } catch { }
            if (string.IsNullOrEmpty(culture))
            {
                try { culture = CultureInfo.CurrentCulture.Name; } catch { }
            }
            culture = (culture ?? "").ToLowerInvariant();

            if (culture.StartsWith("zh")) return 0;
            if (culture.StartsWith("en")) return 1;
            if (culture.StartsWith("ru")) return 2;
            if (culture.StartsWith("ja")) return 3;
            if (culture.StartsWith("ko")) return 4;
            if (culture.StartsWith("es")) return 5;
            if (culture.StartsWith("fr")) return 6;
            if (culture.StartsWith("de")) return 7;
            if (culture.StartsWith("pt")) return 8;
            if (culture.StartsWith("it")) return 9;
            if (culture.StartsWith("ar")) return 10;
            if (culture.StartsWith("hi")) return 11;
            if (culture.StartsWith("tr")) return 12;
            if (culture.StartsWith("vi")) return 13;
            if (culture.StartsWith("th")) return 14;
            if (culture.StartsWith("pl")) return 15;
            if (culture.StartsWith("nl")) return 16;
            if (culture.StartsWith("uk")) return 17;
            if (culture.StartsWith("fa")) return 18;
            if (culture.StartsWith("he")) return 19;
            if (culture.StartsWith("el")) return 20;
            if (culture.StartsWith("sv")) return 21;
            if (culture.StartsWith("cs")) return 22;
            if (culture.StartsWith("ro")) return 23;
            if (culture.StartsWith("hu")) return 24;
            if (culture.StartsWith("id")) return 25;
            if (culture.StartsWith("ms")) return 26;
            if (culture.StartsWith("fil") || culture.StartsWith("tl")) return 27;
            return 1;
        }

        string UiText(string zh, string en, string ru)
        {
            int column = -1;
            switch (zh)
            {
                case "原版聊天大小": column = 0; break;
                case "语言": column = 1; break;
                case "翻译 API": column = 2; break;
                case "缓存条数": column = 23; break;
                case "实时翻译": column = 3; break;
                case "翻译器": column = 5; break;
                case "提及": column = 6; break;
                case "自动关闭": column = 7; break;
                case "发送": column = 8; break;
                case "发送中...": column = 9; break;
                case "输入消息...": column = 10; break;
                case "翻译目标：": column = 11; break;
                case "开始翻译": column = 12; break;
                case "翻译结果将在这里显示。": column = 13; break;
                case "输入要翻译的文本...": column = 14; break;
                case "复制原文": column = 15; break;
                case "复制译文": column = 16; break;
                case "关闭": column = 17; break;
                case "清空": column = 18; break;
                case "翻译中...": column = 19; break;
                case "翻译失败，请检查网络或更换翻译 API。": column = 20; break;
                case "请输入需要翻译的内容。": column = 21; break;
                case "正在翻译...": column = 22; break;
            }

            if (column >= 0 && _receiveLangIndex >= 0 && _receiveLangIndex < _uiTranslations.Length &&
                column < _uiTranslations[_receiveLangIndex].Length &&
                !string.IsNullOrEmpty(_uiTranslations[_receiveLangIndex][column]))
                return _uiTranslations[_receiveLangIndex][column];

            if (_receiveLangIndex == 0) return zh;
            if (_receiveLangIndex == 2) return ru;
            return en;
        }

        void FitButtonText(Text text, int maxSize)
        {
            if (text == null) return;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 9;
            text.resizeTextMaxSize = maxSize;
            text.alignment = TextAnchor.MiddleCenter;
        }

        void SetNamedButtonText(string objectName, string value, int maxSize = 14)
        {
            if (_uiRoot == null) return;

            Text t;
            if (!_namedTextCache.TryGetValue(objectName, out t) || t == null)
            {
                Transform[] all = _uiRoot.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i].name != objectName) continue;
                    t = all[i].GetComponentInChildren<Text>(true);
                    _namedTextCache[objectName] = t;
                    break;
                }
            }

            if (t != null)
            {
                t.text = value;
                FitButtonText(t, maxSize);
            }
        }

        void RefreshTranslateButtonLabels()
        {
            string language = _supportedLanguages[_receiveLangIndex];

            // 下拉框标题也必须随当前选择的界面语言刷新。
            SetNamedButtonText("LanguageDropdownLabel",
                UiText("语言", "Language", "Язык"), 13);

            SetNamedButtonText("ApiDropdownLabel",
                UiText("翻译 API", "Translation API", "API перевода"), 13);

            SetNamedButtonText("CacheLimitDropdownLabel",
                UiText("缓存条数", "Cache limit", "Лимит сообщений"), 13);
            if (_chatSizeLabel != null)
                _chatSizeLabel.text = UiText("原版聊天大小", "Original chat size", "Размер чата");
            if (_translateToBtnText != null)
            {
                _translateToBtnText.text = language + "  ▼";
                FitButtonText(_translateToBtnText, 13);
            }
            if (_translatorApiBtnText != null)
            {
                _translatorApiBtnText.text = _apiNames[Mathf.Clamp(_currentApiIndex, 0, _apiNames.Length - 1)] + "  ▼";
                FitButtonText(_translatorApiBtnText, 13);
            }
            if (_cacheLimitBtnText != null)
            {
                _cacheLimitBtnText.text = _maxCacheMessages + " 条  ▼";
                FitButtonText(_cacheLimitBtnText, 13);
            }
            if (_realtimeBtnText != null)
            {
                _realtimeBtnText.text = UiText("实时翻译", "Live translate", "Перевод чата");
                FitButtonText(_realtimeBtnText, 13);
            }
            if (_manualTranslatorBtnText != null)
            {
                _manualTranslatorBtnText.text = UiText("翻译器", "Translator", "Переводчик");
                FitButtonText(_manualTranslatorBtnText, 13);
            }
            if (_mentionBtnText != null)
            {
                _mentionBtnText.text = UiText("提及", "Mention", "Упомянуть");
                FitButtonText(_mentionBtnText, 12);
            }
            if (_autoCloseBtnText != null)
            {
                _autoCloseBtnText.text = UiText("自动关闭", "Auto close", "Автозакрытие");
                FitButtonText(_autoCloseBtnText, 12);
            }
            if (_initializeChatBtnText != null)
            {
                _initializeChatBtnText.text = _initializeChatLabels[Mathf.Clamp(_receiveLangIndex, 0, _initializeChatLabels.Length - 1)];
                FitButtonText(_initializeChatBtnText, 12);
            }
            if (_sendButtonText != null)
            {
                _sendButtonText.text = UiText("发送", "Send", "Отправить");
                FitButtonText(_sendButtonText, 25);
            }
            if (_sendLoadingText != null)
                _sendLoadingText.text = UiText("发送中...", "Sending...", "Отправка...");

            if (_inputField != null && _inputField.placeholder is Text)
                ((Text)_inputField.placeholder).text = UiText("输入消息...", "Enter message...", "Введите сообщение...");
            if (_manualTargetText != null)
                _manualTargetText.text = UiText("翻译目标：", "Target: ", "Перевод на: ") + _supportedLanguages[_translatorTargetLangIndex];
            if (_manualTranslateButtonText != null)
                _manualTranslateButtonText.text = UiText("开始翻译", "Translate", "Перевести");
            if (_manualResultText != null && string.IsNullOrEmpty(_manualResultText.text))
                _manualResultText.text = UiText("翻译结果将在这里显示。", "Translation will appear here.", "Здесь появится перевод.");
            if (_manualSourceInput != null && _manualSourceInput.placeholder is Text)
                ((Text)_manualSourceInput.placeholder).text = UiText("输入要翻译的文本...", "Enter text to translate...", "Введите текст для перевода...");
            SetNamedButtonText("ManualCopySource", UiText("复制原文", "Copy source", "Копировать оригинал"), 13);
            SetNamedButtonText("ManualCopyResult", UiText("复制译文", "Copy translation", "Копировать перевод"), 13);
            SetNamedButtonText("ManualTranslatorClose", UiText("关闭", "Close", "Закрыть"), 13);
            SetNamedButtonText("Q", UiText("清空", "Clear", "Очистить"), 12);

            if (_realtimeSwitchImg != null)
                _realtimeSwitchImg.sprite = _realtimeTranslate ? _switchOnSprite : _switchOffSprite;
            if (_manualTranslatorSwitchImg != null)
                _manualTranslatorSwitchImg.sprite = (_manualTranslatorPanel != null && _manualTranslatorPanel.activeSelf) ? _switchOnSprite : _switchOffSprite;
            if (_autoCloseSwitchImg != null)
                _autoCloseSwitchImg.sprite = _autoClose ? _switchOnSprite : _switchOffSprite;
        }

        void OnTranslateToClicked()
        {
            _receiveLangIndex = (_receiveLangIndex + 1) % _supportedLanguages.Count;
            OnReceiveLanguageChanged();
        }

        void OnTranslatorApiClicked()
        {
            _currentApiIndex = (_currentApiIndex + 1) % _apiNames.Length;
            _transCache.Clear();
            PlayerPrefs.SetInt(API_PREF_KEY, _currentApiIndex);
            PlayerPrefs.Save();
            RefreshTranslateButtonLabels();
        }

        void OnLanguageDropdownChanged(int index)
        {
            _receiveLangIndex = Mathf.Clamp(index, 0, _supportedLanguages.Count - 1);
            OnReceiveLanguageChanged();
        }
        void OnReceiveLanguageChanged()
        {
            PlayerPrefs.SetInt(RECV_PREF_KEY, _receiveLangIndex);
            PlayerPrefs.Save();
            RefreshTranslateButtonLabels();

            // 递增 generation，让进行中的 CoTranslateTask 在下次检查时 yield break，不写缓存
            _chatResetGeneration++;
            _transQueue.Clear();
            _pendingTrans.Clear();
            _waitingLines.Clear();
            _transCache.Clear();

            // 清空所有行的旧译文，回到原文状态
            bool changed = false;
            foreach (var line in _allLines)
            {
                if (line == null) continue;
                if (line.IsTranslating || line.IsTranslated || !string.IsNullOrEmpty(line.TranslatedMessage))
                {
                    line.TranslatedMessage = null;
                    line.IsTranslated = false;
                    line.IsTranslating = false;
                    line.DisplayMessage = line.Message;
                    UpdateRow(line, false);
                    changed = true;
                }
            }
            if (changed && _isOpen && _messageContent != null)
            {
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(_messageContent);
            }
            RefreshOriginalChatItems();
        }

        void OnApiDropdownChanged(int index)
        {
            _currentApiIndex = Mathf.Clamp(index, 0, _apiNames.Length - 1);
            _transCache.Clear();
            PlayerPrefs.SetInt(API_PREF_KEY, _currentApiIndex);
            PlayerPrefs.Save();
            RefreshTranslateButtonLabels();
        }

        void OnCacheLimitDropdownChanged(int index)
        {
            int[] limits = { 1000, 750, 500, 250, 150 };
            if (index < 0 || index >= limits.Length) return;

            _maxCacheMessages = limits[index];
            PlayerPrefs.SetInt(CACHE_LIMIT_PREF_KEY, _maxCacheMessages);
            PlayerPrefs.Save();
            TrimCache();

            if (_messageContent != null)
            {
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(_messageContent);
            }
            RefreshTranslateButtonLabels();
        }

        // 实时翻译：开 -> 新 UI 与原版聊天都显示译文；关 -> 都显示原文
        void OnRealtimeTranslateClicked()
        {
            _realtimeTranslate = !_realtimeTranslate;
            PlayerPrefs.SetInt(REALTIME_PREF_KEY, _realtimeTranslate ? 1 : 0);
            PlayerPrefs.Save();
            RefreshTranslateButtonLabels();

            if (_realtimeTranslate)
            {
                foreach (var line in _allLines)
                {
                    if (line == null) continue;

                    if (!string.IsNullOrEmpty(line.TranslatedMessage))
                    {
                        line.DisplayMessage = line.TranslatedMessage;
                        line.IsTranslated = true;
                        line.IsTranslating = false;
                        UpdateRow(line, false);      // 只改文字
                    }
                    else if (!line.IsTranslating && !line.IsTranslated)
                    {
                        EnqueueTranslation(line, true);
                    }
                }
            }
            else
            {
                foreach (var line in _allLines)
                {
                    if (line == null) continue;
                    line.DisplayMessage = line.Message;
                    UpdateRow(line, false);          // 只改文字
                }
            }

            // 全部改完，最后统一排一次版
            if (_isOpen && _messageContent != null)
            {
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(_messageContent);
            }

            RefreshOriginalChatItems();
        }

        // 手动翻译器开关
        void OnManualTranslatorClicked()
        {
            if (_manualTranslatorPanel == null) return;
            _manualTranslatorPanel.SetActive(!_manualTranslatorPanel.activeSelf);
            RefreshTranslateButtonLabels();
            if (_manualTranslatorPanel.activeSelf && _manualSourceInput != null)
            {
                if (EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(_manualSourceInput.gameObject);
                _manualSourceInput.ActivateInputField();
            }
            else if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        void OnManualTargetLanguageClicked()
        {
            _translatorTargetLangIndex = (_translatorTargetLangIndex + 1) % _supportedLanguages.Count;
            PlayerPrefs.SetInt(MANUAL_TRANSLATOR_LANG_PREF_KEY, _translatorTargetLangIndex);
            PlayerPrefs.Save();
            RefreshTranslateButtonLabels();
        }

        void OnManualTranslateClicked()
        {
            if (_manualTranslateBusy || _manualSourceInput == null || _manualResultText == null) return;
            string source = (_manualSourceInput.text ?? "").Trim();
            if (string.IsNullOrEmpty(source))
            {
                _manualResultText.text = UiText("请输入需要翻译的内容。", "Enter some text to translate.", "Введите текст для перевода.");
                return;
            }

            _manualTranslateBusy = true;
            if (_manualTranslateButton != null) _manualTranslateButton.interactable = false;
            if (_manualTranslateButtonText != null) _manualTranslateButtonText.text = UiText("翻译中...", "Translating...", "Перевод...");
            _manualResultText.text = UiText("正在翻译...", "Translating...", "Идёт перевод...");
            StartCoroutine(CoExecuteTranslationRequest(source, _currentApiIndex, _translatorTargetLangIndex, 25,
                (success, result) =>
                {
                    _manualTranslateBusy = false;
                    if (_manualTranslateButton != null) _manualTranslateButton.interactable = true;
                    if (_manualTranslateButtonText != null) _manualTranslateButtonText.text = UiText("开始翻译", "Translate", "Перевести");
                    _manualResultText.text = success && !string.IsNullOrEmpty(result) ? result : UiText("翻译失败，请检查网络或更换翻译 API。", "Translation failed. Check your connection or try another API.", "Ошибка перевода. Проверьте сеть или выберите другой API.");
                }));
        }

        void OnManualCopySourceClicked()
        {
            if (_manualSourceInput != null && !string.IsNullOrEmpty(_manualSourceInput.text))
                GUIUtility.systemCopyBuffer = _manualSourceInput.text;
        }

        void OnManualCopyResultClicked()
        {
            if (_manualResultText != null && !string.IsNullOrEmpty(_manualResultText.text))
                GUIUtility.systemCopyBuffer = _manualResultText.text;
        }

        // ================= 原版聊天大小滑条 =================

        void ResolveOriginalChatSizeMethods()
        {
            if (_sizePanelGetCurMethod == null)
                _sizePanelGetCurMethod = AccessTools.Method(typeof(MenuSliderPanel), "GetCur", Type.EmptyTypes);
            if (_sizePanelSetCurMethod == null)
                _sizePanelSetCurMethod = AccessTools.Method(typeof(MenuSliderPanel), "SetCur", new[] { typeof(float), typeof(bool) });
        }

        float ReadOriginalChatSize()
        {
            try
            {
                if (NetChat.me != null && NetChat.me.sizePanel != null)
                {
                    ResolveOriginalChatSizeMethods();
                    if (_sizePanelGetCurMethod != null)
                        return Convert.ToSingle(_sizePanelGetCurMethod.Invoke(NetChat.me.sizePanel, null));
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("NewChat read original chat size failed: " + e.Message);
            }
            return GetOriginalChatScale();
        }

        void SyncChatSizeSlider()
        {
            if (_chatSizeSlider == null || NetChat.me == null) return;

            float value = Mathf.Clamp(ReadOriginalChatSize(), 0.3f, 2f);
            _updatingChatSizeSlider = true;
            _chatSizeSlider.value = value;
            UpdateChatSizeValueText(value);
            _updatingChatSizeSlider = false;
            _chatSizeSyncedOnce = NetChat.me.sizePanel != null;
        }

        void OnChatSizeSliderChanged(float value)
        {
            if (_updatingChatSizeSlider) return;

            value = Mathf.Clamp(value, 0.3f, 2f);
            UpdateChatSizeValueText(value);

            try
            {
                if (NetChat.me == null || NetChat.me.sizePanel == null) return;

                ResolveOriginalChatSizeMethods();
                if (_sizePanelSetCurMethod != null)
                {
                    _sizePanelSetCurMethod.Invoke(NetChat.me.sizePanel, new object[] { value, false });
                    NetChat.me.ChangeSizePanel();
                    PlayerPrefs.SetFloat(CHAT_SIZE_PREF_KEY, value);
                    PlayerPrefs.Save();
                }
                else
                {
                    if (NetChat.me.chatScale != null)
                        NetChat.me.chatScale.localScale = new Vector3(value, value, 1f);
                    PlayerPrefs.SetFloat(CHAT_SIZE_PREF_KEY, value);
                    PlayerPrefs.Save();
                }
            }
            catch (Exception e)
            {
                Debug.LogError("NewChat change original chat size failed: " + e);
            }
        }

        void UpdateChatSizeValueText(float value)
        {
            if (_chatSizeValueText != null)
            {
                float shown = Mathf.Floor(value * 10f) / 10f;
                _chatSizeValueText.text = shown.ToString("0.0");
            }
        }

        void BuildChatSizeControl(Transform parent)
        {
            _chatSizeLabel = CreateText(parent, "ChatSizeLabel", 15, Color.white, TextAnchor.MiddleLeft);
            _chatSizeLabel.text = UiText("原版聊天大小", "Original chat size", "Размер чата");
            // 按照参考布局：左侧标题、中间长滑条、右侧当前数值。
            // 三者使用相同的顶部坐标和高度，确保垂直居中对齐。
            FixedTopLeft(_chatSizeLabel.rectTransform,
                145f, 104f, 330f, 56f);

            _chatSizeValueText = CreateText(parent, "ChatSizeValue", 15, Color.white, TextAnchor.MiddleRight);

            var sliderGo = new GameObject("OriginalChatSizeSlider", typeof(RectTransform), typeof(Image), typeof(Slider));
            sliderGo.transform.SetParent(parent, false);
            var sliderRt = sliderGo.GetComponent<RectTransform>();
            FixedTopLeft(sliderRt, 252.88f, 123.94f, 400f, 20f);

            FixedTopLeft(_chatSizeValueText.rectTransform, 605f, 109f, 80f, 48f);

            var track = sliderGo.GetComponent<Image>();
            track.color = new Color(1f, 1f, 1f, 0.16f);
            track.sprite = _roundSprite;
            track.type = Image.Type.Sliced;
            track.raycastTarget = true;

            var fillAreaGo = new GameObject("Fill Area", typeof(RectTransform));
            fillAreaGo.transform.SetParent(sliderGo.transform, false);
            var fillAreaRt = fillAreaGo.GetComponent<RectTransform>();
            fillAreaRt.anchorMin = new Vector2(0f, 0.25f);
            fillAreaRt.anchorMax = new Vector2(1f, 0.75f);
            fillAreaRt.offsetMin = new Vector2(8f, 0f);
            fillAreaRt.offsetMax = new Vector2(-8f, 0f);

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(fillAreaGo.transform, false);
            var fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            var fillImg = fillGo.GetComponent<Image>();
            fillImg.color = new Color(0.28f, 0.58f, 0.96f, 0.90f);
            fillImg.sprite = _roundSprite;
            fillImg.type = Image.Type.Sliced;
            fillImg.raycastTarget = false;

            var handleAreaGo = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleAreaGo.transform.SetParent(sliderGo.transform, false);
            var handleAreaRt = handleAreaGo.GetComponent<RectTransform>();
            handleAreaRt.anchorMin = Vector2.zero;
            handleAreaRt.anchorMax = Vector2.one;
            handleAreaRt.offsetMin = new Vector2(8f, 0f);
            handleAreaRt.offsetMax = new Vector2(-8f, 0f);

            var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleGo.transform.SetParent(handleAreaGo.transform, false);
            var handleRt = handleGo.GetComponent<RectTransform>();
            // 小型圆角手柄：高度与蓝色进度条接近，避免默认手柄过大、过亮。
            handleRt.sizeDelta = new Vector2(18f, 18f);
            var handleImg = handleGo.GetComponent<Image>();
            handleImg.sprite = _roundSprite;
            handleImg.type = Image.Type.Simple;
            handleImg.color = new Color(0.76f, 0.81f, 0.89f, 0.96f);
            handleImg.raycastTarget = true;

            _chatSizeSlider = sliderGo.GetComponent<Slider>();
            _chatSizeSlider.minValue = 0.3f;
            _chatSizeSlider.maxValue = 2f;
            _chatSizeSlider.wholeNumbers = false;
            _chatSizeSlider.direction = Slider.Direction.LeftToRight;
            _chatSizeSlider.fillRect = fillRt;
            _chatSizeSlider.handleRect = handleRt;
            _chatSizeSlider.targetGraphic = handleImg;
            _chatSizeSlider.transition = Selectable.Transition.None;
            _chatSizeSlider.onValueChanged.AddListener(OnChatSizeSliderChanged);
            _chatSizeSlider.value = 1f;
            UpdateChatSizeValueText(1f);
        }

        float GetOriginalChatScale()
        {
            try
            {
                if (NetChat.me != null)
                {
                    if (!_chatScaleFieldResolved)
                    {
                        _chatScaleFieldResolved = true;
                        _chatScaleField = AccessTools.Field(typeof(NetChat), "chatScale");
                    }
                    RectTransform scaleRect = _chatScaleField != null ? _chatScaleField.GetValue(NetChat.me) as RectTransform : null;
                    if (scaleRect != null)
                    {
                        float scale = scaleRect.localScale.x;
                        if (scale > 0.1f) return scale;
                    }
                }
            }
            catch { }
            return 1f;
        }

        // ================= 翻译任务 =================

        void EnqueueTranslation(ChatLine line, bool bypassRecentMessageGuard = false)
        {
            if (line == null || string.IsNullOrEmpty(line.Message)) return;
            // 已有译文，不重复翻译
            if (line.IsTranslated && !string.IsNullOrEmpty(line.TranslatedMessage)) return;
            // 正在翻译，跳过
            if (line.IsTranslating) return;

            string targetLang = _supportedLanguages[_receiveLangIndex];
            string cleanText = Regex.Replace(line.Message, "<.*?>", string.Empty);

            string mentionPrefix = "";
            string bodyText = cleanText;
            int sepIndex = cleanText.IndexOf(PREFIX_SEPARATOR);
            if (sepIndex >= 0)
            {
                mentionPrefix = cleanText.Substring(0, sepIndex + 1).TrimEnd();
                bodyText = cleanText.Substring(sepIndex + 1).TrimStart();
            }

            string uniqueKey = line.Nick + "|" + cleanText;
            float now = Time.realtimeSinceStartup;
            if (!bypassRecentMessageGuard && _recentMessages.ContainsKey(uniqueKey) && (now - _recentMessages[uniqueKey] < 2.0f))
                return;
            _recentMessages[uniqueKey] = now;

            if (_recentMessages.Count > 100)
            {
                var toRemove = new List<string>();
                foreach (var kvp in _recentMessages)
                    if (now - kvp.Value > 5.0f) toRemove.Add(kvp.Key);
                foreach (var k in toRemove) _recentMessages.Remove(k);
            }

            if (string.IsNullOrWhiteSpace(bodyText))
                return;

            bool isTarget = IsTargetLanguage(targetLang, bodyText);
            if (isTarget || IsJunkText(bodyText))
                return;

            string cacheKey = targetLang + "_" + bodyText;

            if (_transCache.ContainsKey(cacheKey))
            {
                string displayText = string.IsNullOrEmpty(mentionPrefix)
                    ? _transCache[cacheKey]
                    : mentionPrefix + " " + _transCache[cacheKey];

                if (line.TranslatedMessage == displayText) return; // 已经是译文

                line.TranslatedMessage = displayText;
                line.DisplayMessage = displayText;
                line.IsTranslated = true;
                UpdateRow(line);
                RefreshOriginalChatItem(line.Id);
                return;
            }

            if (_pendingTrans.Contains(cacheKey))
            {
                if (!_waitingLines.ContainsKey(cacheKey))
                    _waitingLines[cacheKey] = new List<ChatLine>();
                if (!_waitingLines[cacheKey].Contains(line))
                    _waitingLines[cacheKey].Add(line);
                line.IsTranslating = true;
                return;
            }

            _pendingTrans.Add(cacheKey);
            line.IsTranslating = true;
            _transQueue.Enqueue(new TranslationTask
            {
                Line = line,
                CacheKey = cacheKey,
                Body = bodyText,
                MentionPrefix = mentionPrefix
            });
        }

        IEnumerator CoTranslateTask(TranslationTask task)
        {
            _isTranslating = true;
            int taskGeneration = _chatResetGeneration;
            try
            {
                string finalText = "";
                bool requestSuccess = false;

                int maxRetries = 3;
                for (int attempt = 1; attempt <= maxRetries; attempt++)
                {
                    requestSuccess = false;
                    yield return StartCoroutine(CoExecuteTranslationRequest(
                        task.Body, _currentApiIndex, _receiveLangIndex, 15,
                        (success, result) =>
                        {
                            if (success && !string.IsNullOrEmpty(result))
                            {
                                finalText = result;
                                requestSuccess = true;
                            }
                        }));

                    if (taskGeneration != _chatResetGeneration) yield break;
                    if (requestSuccess) break;
                    if (attempt < maxRetries) yield return new WaitForSeconds(0.5f);
                }

                if (!requestSuccess)
                {
                    finalText = "[原] " + task.Body;
                }
                else
                {
                    finalText = finalText.Replace("\n", " ").Replace("\r", " ").Trim();
                    _transCache[task.CacheKey] = finalText;
                }

                string displayText = string.IsNullOrEmpty(task.MentionPrefix)
                    ? finalText
                    : task.MentionPrefix + " " + finalText;

                if (task.Line != null)
                {
                    if (requestSuccess)
                        task.Line.TranslatedMessage = displayText;
                    task.Line.DisplayMessage = _realtimeTranslate ? displayText : task.Line.Message;
                    task.Line.IsTranslating = false;
                    task.Line.IsTranslated = requestSuccess;
                    UpdateRow(task.Line);

                    if (requestSuccess && _realtimeTranslate)
                        RefreshOriginalChatItem(task.Line.Id);
                }

                if (_waitingLines.TryGetValue(task.CacheKey, out var waiters))
                {
                    foreach (var wLine in waiters)
                    {
                        if (wLine == null) continue;
                        string waiterDisplay = string.IsNullOrEmpty(task.MentionPrefix)
                            ? finalText
                            : (task.MentionPrefix + " " + finalText);
                        if (requestSuccess)
                            wLine.TranslatedMessage = waiterDisplay;
                        wLine.DisplayMessage = _realtimeTranslate ? waiterDisplay : wLine.Message;
                        wLine.IsTranslating = false;
                        wLine.IsTranslated = requestSuccess;
                        UpdateRow(wLine);

                        if (requestSuccess && _realtimeTranslate)
                            RefreshOriginalChatItem(wLine.Id);
                    }
                    _waitingLines.Remove(task.CacheKey);
                }
            }
            finally
            {
                if (taskGeneration == _chatResetGeneration)
                    _pendingTrans.Remove(task.CacheKey);
                _isTranslating = false;
            }
        }

        string GetApiLangCode(int index)
        {
            string lang = _supportedLanguages[index];
            switch (lang)
            {
                case "中文": return "zh-CN";
                case "English": return "en";
                case "Русский": return "ru";
                case "日本語": return "ja";
                case "한국어": return "ko";
                case "Español": return "es";
                case "Français": return "fr";
                case "Deutsch": return "de";
                case "Português": return "pt";
                case "Italiano": return "it";
                case "العربية": return "ar";
                case "हिन्दी": return "hi";
                case "Türkçe": return "tr";
                case "Tiếng Việt": return "vi";
                case "ไทย": return "th";
                case "Polski": return "pl";
                case "Nederlands": return "nl";
                case "Українська": return "uk";
                case "فارسی": return "fa";
                case "עברית": return "he";
                case "Ελληνικά": return "el";
                case "Svenska": return "sv";
                case "Čeština": return "cs";
                case "Română": return "ro";
                case "Magyar": return "hu";
                case "Indonesia": return "id";
                case "Malaysia": return "ms";
                case "Filipino": return "tl";
                default: return "en";
            }
        }

        bool IsTargetLanguage(string targetLangName, string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            bool cjk = false, kana = false, hangul = false, cyrillic = false, arabic = false, latin = false;
            bool spanish = false, french = false, german = false, turkish = false, polish = false, vietnamese = false;
            foreach (char c in text)
            {
                if (c >= 0x4e00 && c <= 0x9fff) cjk = true;
                if (c >= 0x3040 && c <= 0x30ff) kana = true;
                if (c >= 0xac00 && c <= 0xd7af) hangul = true;
                if (c >= 0x0400 && c <= 0x052f) cyrillic = true;
                if (c >= 0x0600 && c <= 0x06ff) arabic = true;
                if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z')) latin = true;
                char lower = char.ToLowerInvariant(c);
                if ("áéíóúüñ¿¡".IndexOf(lower) >= 0) spanish = true;
                if ("àâçèéêëîïôùûüÿœ".IndexOf(lower) >= 0) french = true;
                if ("äöüß".IndexOf(lower) >= 0) german = true;
                if ("çğıİöşü".IndexOf(c) >= 0) turkish = true;
                if ("ąćęłńóśźż".IndexOf(lower) >= 0) polish = true;
                if ("ăđêôơư".IndexOf(lower) >= 0) vietnamese = true;
            }
            switch (targetLangName)
            {
                case "中文": return cjk && !kana;
                case "Русский":
                case "Українська": return cyrillic;
                case "日本語": return kana || cjk;
                case "한국어": return hangul;
                case "العربية":
                case "فارسی": return arabic;
                case "English":
                    return latin && !cjk && !kana && !hangul && !cyrillic && !arabic &&
                                       !spanish && !french && !german && !turkish && !polish && !vietnamese;
                case "Español": return spanish;
                case "Français": return french;
                case "Deutsch": return german;
                case "Türkçe": return turkish;
                case "Polski": return polish;
                case "Tiếng Việt": return vietnamese;
                default: return false;
            }
        }

        bool IsJunkText(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return true;
            if (text.Contains("http://") || text.Contains("https://") || text.Contains("www.")) return true;

            bool hasLetter = false;
            foreach (char c in text)
            {
                if (char.IsLetter(c)) { hasLetter = true; break; }
            }
            return !hasLetter;
        }

        IEnumerator CoExecuteTranslationRequest(string text, int apiIndex, int langIndex, int timeoutSeconds, Action<bool, string> callback)
        {
            string targetLang = _supportedLanguages[langIndex];
            string targetLangCode = GetApiLangCode(langIndex);
            string resultText = "";
            bool isSuccess = false;

            if (apiIndex == 0)
            {
                string url = "https://index-translate.bilibili.com/v1/chat/completions";
                string safeOriginal = text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ");

                string prompt;
                if (targetLang == "中文")
                {
                    prompt = $"You are a strict translation API. Translate the text inside <text> tags to Chinese.\\n" +
                             $"【System Rules】:\\n" +
                             $"1. You MUST complete the translation. NEVER refuse or explain.\\n" +
                             $"2. Output MUST be in Chinese characters (Hanzi). DO NOT use Pinyin or English letters.\\n" +
                             $"3. Translate slang, insults, and profanity accurately. In the Chinese translation, replace only the corresponding vulgar expressions with natural Chinese homophones. Preserve the original meaning and do not alter ordinary words.\\n" +
                             $"4. DO NOT output any URLs, explanations, or unrelated text.\\n" +
                             $"<text>{safeOriginal}</text>";
                }
                else
                {
                    prompt = $"You are a strict translation API. Translate the text inside <text> tags to {targetLang}.\\n" +
                             $"【System Rules】:\\n" +
                             $"1. You MUST complete the translation. NEVER refuse or explain.\\n" +
                             $"2. Output ONLY the translated text in {targetLang}. DO NOT output any URLs, explanations, or unrelated text.\\n" +
                             $"<text>{safeOriginal}</text>";
                }

                string jsonBody = $@"{{ ""model"": ""Index-Translate-35B-A3B"", ""messages"": [ {{""role"": ""user"", ""content"": ""{prompt}""}} ] }}";

                using (UnityWebRequest req = new UnityWebRequest(url, "POST"))
                {
                    req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(jsonBody));
                    req.downloadHandler = new DownloadHandlerBuffer();
                    req.SetRequestHeader("Content-Type", "application/json");
                    req.SetRequestHeader("User-Agent", "Mozilla/5.0");
                    req.timeout = timeoutSeconds;
                    yield return req.SendWebRequest();

                    if (!req.isNetworkError && !req.isHttpError)
                    {
                        resultText = ParseBilibiliResponse(req.downloadHandler.text);
                        if (!string.IsNullOrEmpty(resultText))
                        {
                            resultText = resultText.Trim();
                            if (resultText.StartsWith("<text>") && resultText.EndsWith("</text>"))
                                resultText = resultText.Substring(6, resultText.Length - 13).Trim();
                            if (resultText.StartsWith("[") && resultText.EndsWith("]"))
                                resultText = resultText.Substring(1, resultText.Length - 2).Trim();

                            bool isJunk = false;
                            if (resultText.Contains("linux.do") || resultText.Contains("http://") || resultText.Contains("https://") || resultText.Length > text.Length * 4 + 30)
                                isJunk = true;

                            if (targetLang == "中文")
                            {
                                int letterCount = 0;
                                int hanziCount = 0;
                                foreach (char c in resultText)
                                {
                                    if (char.IsLetter(c) && c < 128) letterCount++;
                                    else if (c >= 0x4e00 && c <= 0x9fa5) hanziCount++;
                                }
                                if (hanziCount == 0 && letterCount > 0) isJunk = true;
                            }

                            if (isJunk) resultText = "";
                        }
                    }
                }
            }
            else if (apiIndex == 1)
            {
                string url = $"https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&tl={targetLangCode}&dt=t&q={UnityWebRequest.EscapeURL(text)}";

                using (UnityWebRequest req = UnityWebRequest.Get(url))
                {
                    req.SetRequestHeader("User-Agent", "Mozilla/5.0");
                    req.timeout = timeoutSeconds;
                    yield return req.SendWebRequest();
                    if (!req.isNetworkError && !req.isHttpError)
                    {
                        resultText = ParseGoogleResponse(req.downloadHandler.text);
                    }
                }
            }
            else if (apiIndex == 2)
            {
                string sourceCode = "en";
                bool hasCyrillic = false, hasCJK = false;
                foreach (char c in text)
                {
                    if (c >= 0x0400 && c <= 0x04ff) hasCyrillic = true;
                    if (c >= 0x4e00 && c <= 0x9fa5) hasCJK = true;
                }
                if (hasCyrillic) sourceCode = "ru";
                if (hasCJK) sourceCode = "zh-CN";

                string url = $"https://api.mymemory.translated.net/get?q={UnityWebRequest.EscapeURL(text)}&langpair={sourceCode}|{targetLangCode}";

                using (UnityWebRequest req = UnityWebRequest.Get(url))
                {
                    req.SetRequestHeader("User-Agent", "Mozilla/5.0");
                    req.timeout = timeoutSeconds;
                    yield return req.SendWebRequest();

                    if (!req.isNetworkError && !req.isHttpError)
                    {
                        string json = req.downloadHandler.text;
                        int idx = json.IndexOf("\"translatedText\":\"");
                        if (idx != -1)
                        {
                            int start = idx + 18;
                            int end = json.IndexOf("\"", start);
                            if (end != -1)
                            {
                                resultText = json.Substring(start, end - start);
                                try { resultText = Regex.Unescape(resultText); } catch { }
                            }
                        }
                    }
                }
            }

            if (!string.IsNullOrEmpty(resultText))
            {
                resultText = resultText.Trim();
                isSuccess = true;
            }

            callback?.Invoke(isSuccess, resultText);
        }

        string ParseBilibiliResponse(string json)
        {
            try
            {
                int contentIndex = json.IndexOf("\"content\":");
                if (contentIndex == -1) return null;
                int start = json.IndexOf("\"", contentIndex + 10);
                if (start == -1) return null;
                start += 1;

                int end = start;
                while (end < json.Length)
                {
                    if (json[end] == '"' && (end == start || json[end - 1] != '\\'))
                        break;
                    end++;
                }
                if (end >= json.Length) return null;

                string result = json.Substring(start, end - start);
                try { result = Regex.Unescape(result); } catch { }
                return result;
            }
            catch { }
            return null;
        }

        string ParseGoogleResponse(string json)
        {
            try
            {
                int startIndex = json.IndexOf("[[[\"");
                if (startIndex == -1) return null;
                startIndex += 4;

                int endIndex = startIndex;
                while (endIndex < json.Length)
                {
                    if (json[endIndex] == '"' && (endIndex == startIndex || json[endIndex - 1] != '\\'))
                        break;
                    endIndex++;
                }
                if (endIndex >= json.Length) return null;

                string result = json.Substring(startIndex, endIndex - startIndex);
                try { result = Regex.Unescape(result); } catch { }
                return result;
            }
            catch { return null; }
        }

        // ================= SEND 按钮反馈 =================

        void OnSendButtonClicked()
        {
            if (_sendFeedbackRunning) return;
            if (_sendFeedbackCo != null) StopCoroutine(_sendFeedbackCo);
            _sendFeedbackCo = StartCoroutine(CoSendButtonFeedback());
        }

        IEnumerator CoSendButtonFeedback()
        {
            _sendFeedbackRunning = true;
            if (_sendButton != null) _sendButton.interactable = false;
            if (_sendButtonText != null) _sendButtonText.gameObject.SetActive(false);
            if (_sendLoadingRoot != null) _sendLoadingRoot.gameObject.SetActive(true);

            Send();

            const float duration = 0.18f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                if (_sendLoadingSpinner != null)
                {
                    _sendLoadingSpinner.Rotate(0f, 0f, 1200f * Time.unscaledDeltaTime);
                }
                yield return null;
            }

            _sendFeedbackCo = null;
            ResetSendButtonState();

            if (_isOpen)
            {
                if (_autoClose)
                {
                    CloseChat();
                }
                else
                {
                    if (EventSystem.current != null)
                        EventSystem.current.SetSelectedGameObject(_inputField.gameObject);
                    _inputField.ActivateInputField();
                }
            }
        }

        void ResetSendButtonState()
        {
            if (_sendLoadingRoot != null) _sendLoadingRoot.gameObject.SetActive(false);
            if (_sendButtonText != null) _sendButtonText.gameObject.SetActive(true);
            if (_sendButton != null) _sendButton.interactable = true;
            _sendFeedbackRunning = false;
        }

        // ================= 按钮点击短暂变白 =================

        IEnumerator CoFlashButton(Image img)
        {
            if (img == null) yield break;
            Color orig = new Color(0f, 0f, 0f, 0.72f);
            img.color = new Color(0.75f, 0.75f, 0.75f, 0.55f);
            yield return new WaitForSecondsRealtime(0.08f);
            if (img != null) img.color = orig;
        }

        // ================= 贴图与 UI 构建 =================

        Sprite CreateRoundedSprite(int size, int radius, bool outlineOnly)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0, Mathf.Max(radius - x, x - (size - 1 - radius)));
                    float dy = Mathf.Max(0, Mathf.Max(radius - y, y - (size - 1 - radius)));
                    bool inside = dx * dx + dy * dy <= radius * radius;
                    bool edge = inside && (x < 2 || y < 2 || x >= size - 2 || y >= size - 2 ||
                                           dx * dx + dy * dy > (radius - 2) * (radius - 2));
                    if (!inside) tex.SetPixel(x, y, new Color(1, 1, 1, 0));
                    else if (outlineOnly) tex.SetPixel(x, y, edge ? Color.white : new Color(1, 1, 1, 0.06f));
                    else tex.SetPixel(x, y, Color.white);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0,
                SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        Sprite CreateCircleSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = (size - 1) * 0.5f;
            float r = size * 0.5f - 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    float alpha = Mathf.Clamp01(r - d + 0.5f);
                    tex.SetPixel(x, y, new Color(1, 1, 1, alpha));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100);
        }

        Sprite CreateLoadingArcSprite(int size, float thickness, float arcDegrees)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = (size - 1) * 0.5f;
            float outerR = size * 0.5f - 1f;
            float innerR = outerR - thickness;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - c;
                    float dy = y - c;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist <= outerR && dist >= innerR)
                    {
                        float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                        if (ang < 0) ang += 360f;
                        float edge = Mathf.Min(outerR - dist, dist - innerR);
                        float alpha = Mathf.Clamp01(edge + 0.5f) * (ang <= arcDegrees ? 1f : 0f);
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                    }
                    else
                    {
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, 0f));
                    }
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        Sprite CreateSwitchSprite(int w, int h, bool on)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            float r = h * 0.5f;
            float knobR = r - 4.5f;
            Vector2 knobCenter = on ? new Vector2(w - r, r) : new Vector2(r, r);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float px = x + 0.5f;
                    float py = y + 0.5f;

                    float cx = Mathf.Clamp(px, r, w - r);
                    float dist = Vector2.Distance(new Vector2(px, py), new Vector2(cx, r));
                    float edgeAlpha = Mathf.Clamp01(r - dist + 0.5f);

                    Color col = new Color(0, 0, 0, 0);
                    if (edgeAlpha > 0f)
                    {
                        if (on)
                        {
                            col = new Color(0.49f, 0.82f, 0.43f, edgeAlpha);
                        }
                        else
                        {
                            bool border = (r - dist) < 2.5f;
                            Color baseCol = border
                                ? new Color(0.80f, 0.80f, 0.80f, 1f)
                                : new Color(0.94f, 0.94f, 0.94f, 1f);
                            col = new Color(baseCol.r, baseCol.g, baseCol.b, edgeAlpha);
                        }
                    }

                    float kdShadow = Vector2.Distance(new Vector2(px, py), knobCenter + new Vector2(0f, -2f));
                    float shadowAlpha = Mathf.Clamp01(knobR + 2.5f - kdShadow) * 0.22f;
                    if (shadowAlpha > 0f && edgeAlpha > 0f)
                    {
                        col = new Color(col.r * (1f - shadowAlpha), col.g * (1f - shadowAlpha), col.b * (1f - shadowAlpha), Mathf.Max(col.a, shadowAlpha));
                    }

                    float kd = Vector2.Distance(new Vector2(px, py), knobCenter);
                    float knobAlpha = Mathf.Clamp01(knobR - kd + 0.5f);
                    if (knobAlpha > 0f)
                    {
                        col = Color.Lerp(col, Color.white, knobAlpha);
                        col.a = Mathf.Max(col.a, knobAlpha);
                    }

                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        Text CreateText(Transform parent, string name, int size, Color color, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = _font;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.supportRichText = false;
            t.raycastTarget = false;
            return t;
        }

        Image CreateRoundedImage(Transform parent, string name, Color color, bool outlineStyle = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.sprite = outlineStyle ? _roundOutlineSprite : _roundSprite;
            img.type = Image.Type.Sliced;
            return img;
        }

        Button CreateRoundedButton(Transform parent, string name, string label, Color bg, Color border, int fontSize, Action onClick)
        {
            Color fixedBg = new Color(0f, 0f, 0f, 0.72f);

            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);

            var img = go.GetComponent<Image>();
            img.color = fixedBg;
            img.sprite = _roundSprite;
            img.type = Image.Type.Sliced;
            img.raycastTarget = true;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;

            var text = CreateText(go.transform, "Text", fontSize, Color.white, TextAnchor.MiddleCenter);
            text.text = label;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 9;
            text.resizeTextMaxSize = fontSize;
            Stretch(text.rectTransform, 5f, 3f, 5f, 3f);

            if (onClick != null)
            {
                btn.onClick.AddListener(() => StartCoroutine(CoFlashButton(img)));
                btn.onClick.AddListener(() => onClick());
            }
            return btn;
        }

        Button CreateSwitchButton(Transform parent, string name, string label, Action onClick, out Image switchImg)
        {
            Color fixedBg = new Color(0f, 0f, 0f, 0.72f);

            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);

            var img = go.GetComponent<Image>();
            img.color = fixedBg;
            img.sprite = _roundSprite;
            img.type = Image.Type.Sliced;
            img.raycastTarget = true;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;

            var text = CreateText(go.transform, "Label", 13, Color.white, TextAnchor.UpperCenter);
            text.text = label;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 9;
            text.resizeTextMaxSize = 13;
            text.rectTransform.anchorMin = new Vector2(0, 1);
            text.rectTransform.anchorMax = new Vector2(1, 1);
            text.rectTransform.pivot = new Vector2(0.5f, 1);
            if (name == "RealtimeTranslateBtn")
                text.rectTransform.anchoredPosition = new Vector2(2.22f, 28.5f);
            else if (name == "ManualTranslatorSwitch")
                text.rectTransform.anchoredPosition = new Vector2(-2.95f, 29.24f);
            else
                text.rectTransform.anchoredPosition = new Vector2(0f, -4f);
            text.rectTransform.sizeDelta = new Vector2(0f, 22f);

            var swGo = new GameObject("Switch", typeof(RectTransform), typeof(Image));
            swGo.transform.SetParent(go.transform, false);
            switchImg = swGo.GetComponent<Image>();
            switchImg.sprite = _switchOnSprite;
            switchImg.raycastTarget = false;
            switchImg.preserveAspect = true;

            var swRt = swGo.GetComponent<RectTransform>();
            swRt.anchorMin = swRt.anchorMax = new Vector2(0.5f, 0.5f);
            swRt.pivot = new Vector2(0.5f, 0.5f);
            if (name == "RealtimeTranslateBtn")
                swRt.anchoredPosition = new Vector2(0.74f, 0.16f);
            else if (name == "ManualTranslatorSwitch")
                swRt.anchoredPosition = new Vector2(0f, -0.58f);
            else if (name == "AutoClose")
                swRt.anchoredPosition = new Vector2(0f, -10.92f);
            else
                swRt.anchoredPosition = new Vector2(0f, -22f);
            swRt.sizeDelta = new Vector2(52f, 27f);

            if (onClick != null)
            {
                btn.onClick.AddListener(() => StartCoroutine(CoFlashButton(img)));
                btn.onClick.AddListener(() => onClick());
            }
            return btn;
        }

        InputField CreateRoundedInputField(Transform parent, string name, string placeholder, Color bg, Color border)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(InputField));
            go.transform.SetParent(parent, false);

            var img = go.GetComponent<Image>();
            img.color = bg;
            img.sprite = _roundSprite;
            img.type = Image.Type.Sliced;
            img.raycastTarget = true;

            var field = go.GetComponent<InputField>();
            field.targetGraphic = img;

            var text = CreateText(go.transform, "Text", 18, Color.white, TextAnchor.MiddleLeft);
            Stretch(text.rectTransform, 10, 4, 10, 4);

            var ph = CreateText(go.transform, "Placeholder", 18, new Color(1, 1, 1, 0.55f), TextAnchor.MiddleLeft);
            ph.text = placeholder;
            Stretch(ph.rectTransform, 10, 4, 10, 4);

            field.textComponent = text;
            field.placeholder = ph;
            field.customCaretColor = true;
            field.caretColor = Color.white;
            field.lineType = InputField.LineType.SingleLine;
            return field;
        }

        static void Stretch(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        static void FixedTopLeft(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        void BuildUI()
        {
            var canvasGo = new GameObject("NewChatCanvas",
                typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);

            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 9999;
            _canvasRect = canvasGo.GetComponent<RectTransform>();

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var rootGo = new GameObject("UIRoot", typeof(RectTransform));
            rootGo.transform.SetParent(canvasGo.transform, false);
            var rootRt = rootGo.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = rootRt.offsetMax = Vector2.zero;
            _uiRoot = rootGo;

            var fullBgGo = new GameObject("FullScreenBg", typeof(RectTransform), typeof(Image));
            fullBgGo.transform.SetParent(rootGo.transform, false);
            var fullBgRt = fullBgGo.GetComponent<RectTransform>();
            fullBgRt.anchorMin = Vector2.zero;
            fullBgRt.anchorMax = Vector2.one;
            fullBgRt.offsetMin = fullBgRt.offsetMax = Vector2.zero;
            var fullBgImg = fullBgGo.GetComponent<Image>();
            fullBgImg.color = new Color(0f, 0f, 0f, 0.60f);
            fullBgImg.raycastTarget = false;

            BuildLeftControls(rootGo.transform);
            BuildRightPanel(rootGo.transform);

        }

        void BuildLeftControls(Transform parent)
        {
            var layer = new GameObject("LeftLayer", typeof(RectTransform));
            layer.transform.SetParent(parent, false);
            Stretch(layer.GetComponent<RectTransform>(), 0, 0, 0, 0);

            Color btnBg = new Color(0f, 0f, 0f, 0.72f);

            // 关闭按钮
            var closeBtn = CreateRoundedButton(layer.transform, "CloseBtn", "X",
                btnBg, btnBg, 18, CloseChat);
            var closeImg = closeBtn.GetComponent<Image>();
            if (closeImg != null)
            {
                closeImg.sprite = _circleSprite;
                closeImg.type = Image.Type.Simple;
            }
            FixedTopLeft(closeBtn.GetComponent<RectTransform>(), 62f, 63.8f, 63.9f, 61.7f);

            Text closeText = closeBtn.GetComponentInChildren<Text>(true);
            if (closeText != null)
            {
                closeText.fontSize = 30;
                closeText.resizeTextForBestFit = true;
                closeText.resizeTextMinSize = 24;
                closeText.resizeTextMaxSize = 30;
            }

            var escHint = CreateText(layer.transform, "CloseEscHint", 13, Color.white, TextAnchor.MiddleCenter);
            escHint.text = "[ESC]";
            FixedTopLeft(escHint.rectTransform, 58f, 128f, 72f, 22f);

            // 原版聊天大小滑条
            BuildChatSizeControl(layer.transform);

            // 主输入框
            _inputField = CreateRoundedInputField(layer.transform, "ChatInput",
                "输入消息...",
                btnBg, btnBg);
            _inputField.characterLimit = _chatMaxLen;
            if (_inputField.textComponent != null)
            {
                _inputField.textComponent.fontSize = 28;
                _inputField.textComponent.resizeTextForBestFit = false;
            }
            if (_inputField.placeholder is Text)
            {
                ((Text)_inputField.placeholder).fontSize = 22;
                ((Text)_inputField.placeholder).resizeTextForBestFit = false;
            }
            _inputField.onValueChanged.AddListener(OnBodyChanged);
            FixedTopLeft(_inputField.GetComponent<RectTransform>(), 82.6f, 189.3f, 658.7f, 55.5f);

            // 前缀输入框
            var searchBg = CreateRoundedImage(layer.transform, "PrefixBar",
                new Color(0f, 0f, 0f, 0.55f), false);
            searchBg.raycastTarget = true;
            FixedTopLeft(searchBg.rectTransform, 78.2f, 300.2f, 546.4f, 56.8f);

            var arrowBtn = CreateRoundedButton(searchBg.transform, "Arrow", "提及",
                btnBg, btnBg, 15,
                () =>
                {
                    if (_prefixInput == null) return;
                    string n = _prefixInput.text != null ? _prefixInput.text.Trim() : "";
                    if (!string.IsNullOrEmpty(n))
                    {
                        if (!n.StartsWith("@")) n = "@" + n;
                        if (!n.EndsWith("¦")) n += "¦ ";
                        _prefixInput.text = n;
                    }
                });
            _mentionBtnText = arrowBtn.GetComponentInChildren<Text>();
            var arrowRt = arrowBtn.GetComponent<RectTransform>();
            arrowRt.anchorMin = new Vector2(0, 0);
            arrowRt.anchorMax = new Vector2(0, 1);
            arrowRt.pivot = new Vector2(0, 0.5f);
            arrowRt.anchoredPosition = new Vector2(4f, 0f);
            arrowRt.sizeDelta = new Vector2(56f, -8f);

            _prefixInput = CreateRoundedInputField(searchBg.transform, "PrefixInput",
                "", new Color(0, 0, 0, 0.05f), new Color(0, 0, 0, 0));
            var srt = _prefixInput.GetComponent<RectTransform>();
            srt.anchorMin = Vector2.zero;
            srt.anchorMax = Vector2.one;
            srt.offsetMin = new Vector2(64f, 4f);
            srt.offsetMax = new Vector2(-58f, -4f);
            _prefixInput.characterLimit = _chatMaxLen;
            if (_prefixInput.textComponent != null)
            {
                _prefixInput.textComponent.fontSize = 28;
                _prefixInput.textComponent.resizeTextForBestFit = false;
            }
            if (_prefixInput.placeholder is Text)
            {
                ((Text)_prefixInput.placeholder).fontSize = 22;
                ((Text)_prefixInput.placeholder).resizeTextForBestFit = false;
            }
            _prefixInput.onValueChanged.AddListener(OnPrefixChanged);

            var qBtn = CreateRoundedButton(searchBg.transform, "Q", "清空",
                btnBg, btnBg, 15,
                () =>
                {
                    if (_prefixInput != null) _prefixInput.text = "";
                });
            var qRt = qBtn.GetComponent<RectTransform>();
            qRt.anchorMin = new Vector2(1, 0);
            qRt.anchorMax = new Vector2(1, 1);
            qRt.pivot = new Vector2(1, 0.5f);
            qRt.anchoredPosition = new Vector2(-4f, 0f);
            qRt.sizeDelta = new Vector2(50f, -8f);

            // 翻译语言、翻译 API、缓存条数：统一使用小圆角下拉框。
            const float settingY = 419.9f;
            const float settingLabelY = 394f;
            const float settingH = 48f;
            const float settingStartX = 81.9f;

            _languageDropdownPopup = BuildOptionDropdown(layer.transform, "LanguageDropdown",
                UiText("语言", "Language", "Язык"), _supportedLanguages.ToArray(),
                _receiveLangIndex, settingStartX, settingLabelY, 140f, settingY, settingH,
                OnLanguageDropdownChanged, out _translateToBtnText);

            _apiDropdownPopup = BuildOptionDropdown(layer.transform, "ApiDropdown",
                UiText("翻译 API", "Translation API", "API перевода"), _apiNames,
                _currentApiIndex, settingStartX + 148f, settingLabelY, 140f, settingY, settingH,
                OnApiDropdownChanged, out _translatorApiBtnText);

            string[] cacheOptions = { "1000", "750", "500", "250", "150" };
            int cacheIndex = Array.IndexOf(new[] { 1000, 750, 500, 250, 150 }, _maxCacheMessages);
            if (cacheIndex < 0) cacheIndex = 4;
            _cacheDropdownPopup = BuildOptionDropdown(layer.transform, "CacheLimitDropdown",
                UiText("缓存条数", "Cache limit", "Лимит сообщений"), cacheOptions,
                cacheIndex, settingStartX + 296f, settingLabelY, 120f, settingY, settingH,
                OnCacheLimitDropdownChanged, out _cacheLimitBtnText);

            // 按照用户提供的布局截图应用实时翻译与翻译器控件坐标。
            Image rtSw;
            var realtimeBtn = CreateSwitchButton(layer.transform, "RealtimeTranslateBtn", "实时翻译",
                OnRealtimeTranslateClicked, out rtSw);
            _realtimeSwitchImg = rtSw;
            _realtimeBtnText = realtimeBtn.GetComponentInChildren<Text>();
            FixedTopLeft(realtimeBtn.GetComponent<RectTransform>(), 505.9f, 419.9f, 96f, 48f);

            Image manualSw;
            var manualTranslatorBtn = CreateSwitchButton(layer.transform, "ManualTranslatorSwitch", "翻译器",
                OnManualTranslatorClicked, out manualSw);
            _manualTranslatorSwitchImg = manualSw;
            _manualTranslatorBtnText = manualTranslatorBtn.GetComponentInChildren<Text>();
            FixedTopLeft(manualTranslatorBtn.GetComponent<RectTransform>(), 609.9f, 419.9f, 96f, 48f);

            // 发送按钮
            var sendBtn = CreateRoundedButton(layer.transform, "Send", "发送",
                btnBg, btnBg, 18, OnSendButtonClicked);
            _sendButton = sendBtn;
            _sendButtonText = sendBtn.GetComponentInChildren<Text>();
            if (_sendButtonText != null) _sendButtonText.fontSize = 25;
            FixedTopLeft(sendBtn.GetComponent<RectTransform>(), 81.1f, 527.7f, 275.2f, 109.1f);

            // 手动翻译器面板
            BuildManualTranslatorPanel(layer.transform);

            // 发送加载状态
            var loadingGo = new GameObject("SendLoading", typeof(RectTransform));
            loadingGo.transform.SetParent(sendBtn.transform, false);
            _sendLoadingRoot = loadingGo.GetComponent<RectTransform>();
            _sendLoadingRoot.anchorMin = _sendLoadingRoot.anchorMax = new Vector2(0.5f, 0.5f);
            _sendLoadingRoot.pivot = new Vector2(0.5f, 0.5f);
            _sendLoadingRoot.anchoredPosition = Vector2.zero;
            _sendLoadingRoot.sizeDelta = new Vector2(128f, 40f);

            var spGo = new GameObject("Spinner", typeof(RectTransform), typeof(Image));
            spGo.transform.SetParent(_sendLoadingRoot, false);
            var spImg = spGo.GetComponent<Image>();
            spImg.sprite = _loadingArcSprite;
            spImg.color = Color.white;
            spImg.raycastTarget = false;
            _sendLoadingSpinner = spGo.GetComponent<RectTransform>();
            _sendLoadingSpinner.anchorMin = _sendLoadingSpinner.anchorMax = new Vector2(0f, 0.5f);
            _sendLoadingSpinner.pivot = new Vector2(0.5f, 0.5f);
            _sendLoadingSpinner.anchoredPosition = new Vector2(14f, 0f);
            _sendLoadingSpinner.sizeDelta = new Vector2(28f, 28f);

            var loadTxt = CreateText(_sendLoadingRoot, "LoadingText", 18, Color.white, TextAnchor.MiddleLeft);
            loadTxt.text = "发送中...";
            _sendLoadingText = loadTxt;
            var ltRt = loadTxt.rectTransform;
            ltRt.anchorMin = ltRt.anchorMax = new Vector2(0f, 0.5f);
            ltRt.pivot = new Vector2(0f, 0.5f);
            ltRt.anchoredPosition = new Vector2(32f, 0f);
            ltRt.sizeDelta = new Vector2(96f, 36f);

            _sendLoadingRoot.gameObject.SetActive(false);

            // 自动关闭
            Image autoSw;
            var autoBtn = CreateSwitchButton(layer.transform, "AutoClose", "自动关闭",
                ToggleAutoClose, out autoSw);
            _autoCloseSwitchImg = autoSw;
            _autoCloseBtnText = autoBtn.GetComponentInChildren<Text>();
            FixedTopLeft(autoBtn.GetComponent<RectTransform>(), 394.8f, 544.8f, 95.9f, 73.9f);

            // 初始化聊天
            var initializeChatBtn = CreateRoundedButton(layer.transform, "InitializeChat", "初始化聊天",
                btnBg, btnBg, 13, InitializeChat);
            _initializeChatBtnText = initializeChatBtn.GetComponentInChildren<Text>();
            FixedTopLeft(initializeChatBtn.GetComponent<RectTransform>(), 498f, 544.8f, 142f, 73.9f);
        }

        GameObject BuildOptionDropdown(Transform parent, string objectName, string label,
            string[] options, int selectedIndex, float x, float labelY, float width, float buttonY, float buttonH,
            Action<int> onSelected, out Text valueText)
        {
            var title = CreateText(parent, objectName + "Label", 13, Color.white, TextAnchor.MiddleLeft);
            title.text = label;
            FixedTopLeft(title.rectTransform, x, labelY, width, 20f);

            var button = CreateRoundedButton(parent, objectName + "Button", "",
                new Color(0f, 0f, 0f, 0.72f), Color.clear, 12, null);
            FixedTopLeft(button.GetComponent<RectTransform>(), x, buttonY, width, buttonH);
            valueText = button.GetComponentInChildren<Text>(true);
            valueText.text = options[Mathf.Clamp(selectedIndex, 0, options.Length - 1)] + "  ▼";
            valueText.fontSize = 12;
            valueText.resizeTextForBestFit = true;
            valueText.resizeTextMinSize = 9;
            valueText.resizeTextMaxSize = 12;

            float popupHeight = Mathf.Min(220f, options.Length * 32f + 8f);
            var popup = new GameObject(objectName + "Popup", typeof(RectTransform), typeof(Image));
            popup.transform.SetParent(parent, false);
            var popupRt = popup.GetComponent<RectTransform>();
            FixedTopLeft(popupRt, x, buttonY + buttonH + 5f, width, popupHeight);
            var popupBg = popup.GetComponent<Image>();
            popupBg.sprite = _roundSprite;
            popupBg.type = Image.Type.Sliced;
            popupBg.color = new Color(0.035f, 0.045f, 0.065f, 0.98f);
            popupBg.raycastTarget = true;

            var scrollGo = new GameObject("OptionsScroll", typeof(RectTransform), typeof(ScrollRect));
            scrollGo.transform.SetParent(popup.transform, false);
            Stretch(scrollGo.GetComponent<RectTransform>(), 4f, 4f, 4f, 4f);

            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            viewport.transform.SetParent(scrollGo.transform, false);
            Stretch(viewport.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            viewport.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.001f);

            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            var contentRt = content.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.sizeDelta = new Vector2(0f, options.Length * 32f);
            var layout = content.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 1f;
            layout.padding = new RectOffset(1, 1, 1, 1);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            for (int i = 0; i < options.Length; i++)
            {
                int optionIndex = i;
                var optionButton = CreateRoundedButton(content.transform, "Option_" + i, options[i],
                    Color.black, Color.clear, 12, null);
                var optionRt = optionButton.GetComponent<RectTransform>();
                optionRt.sizeDelta = new Vector2(0f, 31f);
                var optionLayout = optionButton.gameObject.AddComponent<LayoutElement>();
                optionLayout.preferredHeight = 31f;
                optionLayout.minHeight = 31f;
                optionButton.onClick.AddListener(() =>
                {
                    if (onSelected != null) onSelected(optionIndex);
                    HideSettingDropdowns();
                });
            }

            var scroll = scrollGo.GetComponent<ScrollRect>();
            scroll.viewport = viewport.GetComponent<RectTransform>();
            scroll.content = contentRt;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 25f;

            button.onClick.AddListener(() =>
            {
                bool shouldOpen = !popup.activeSelf;
                HideSettingDropdowns();
                popup.SetActive(shouldOpen);
                if (shouldOpen) popup.transform.SetAsLastSibling();
            });

            popup.SetActive(false);
            return popup;
        }

        void HideSettingDropdowns()
        {
            if (_languageDropdownPopup != null) _languageDropdownPopup.SetActive(false);
            if (_apiDropdownPopup != null) _apiDropdownPopup.SetActive(false);
            if (_cacheDropdownPopup != null) _cacheDropdownPopup.SetActive(false);
        }

        void BuildManualTranslatorPanel(Transform parent)
        {
            var panelGo = new GameObject("ManualTranslatorPanel", typeof(RectTransform), typeof(Image));
            panelGo.transform.SetParent(parent, false);
            _manualTranslatorPanel = panelGo;
            var panelRt = panelGo.GetComponent<RectTransform>();
            FixedTopLeft(panelRt, 81.1f, 650f, 658.7f, 390f);
            var panelImg = panelGo.GetComponent<Image>();
            panelImg.color = new Color(0f, 0f, 0f, 0.82f);
            panelImg.sprite = _roundSprite;
            panelImg.type = Image.Type.Sliced;
            panelImg.raycastTarget = true;

            _manualSourceInput = CreateRoundedInputField(panelGo.transform, "ManualSourceInput",
                "输入要翻译的文本...", new Color(0f, 0f, 0f, 0.65f), Color.clear);
            var sourceRt = _manualSourceInput.GetComponent<RectTransform>();
            FixedTopLeft(sourceRt, 10f, 10f, 638f, 92f);
            _manualSourceInput.lineType = InputField.LineType.MultiLineNewline;
            _manualSourceInput.textComponent.alignment = TextAnchor.UpperLeft;
            _manualSourceInput.textComponent.horizontalOverflow = HorizontalWrapMode.Wrap;
            _manualSourceInput.textComponent.verticalOverflow = VerticalWrapMode.Overflow;
            _manualSourceInput.textComponent.supportRichText = false;

            var targetBtn = CreateRoundedButton(panelGo.transform, "ManualTargetLanguage", "翻译目标：中文",
                Color.black, Color.black, 14, OnManualTargetLanguageClicked);
            _manualTargetText = targetBtn.GetComponentInChildren<Text>();
            FixedTopLeft(targetBtn.GetComponent<RectTransform>(), 10f, 110f, 300f, 48f);

            _manualTranslateButton = CreateRoundedButton(panelGo.transform, "ManualTranslateButton", "开始翻译",
                Color.black, Color.black, 16, OnManualTranslateClicked);
            _manualTranslateButtonText = _manualTranslateButton.GetComponentInChildren<Text>();
            FixedTopLeft(_manualTranslateButton.GetComponent<RectTransform>(), 320f, 110f, 328f, 48f);

            var resultBg = CreateRoundedImage(panelGo.transform, "ManualResultBackground",
                new Color(0f, 0f, 0f, 0.55f), false);
            FixedTopLeft(resultBg.rectTransform, 10f, 168f, 638f, 150f);
            _manualResultText = CreateText(resultBg.transform, "ManualResultText", 18, Color.white, TextAnchor.UpperLeft);
            _manualResultText.supportRichText = false;
            _manualResultText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _manualResultText.verticalOverflow = VerticalWrapMode.Overflow;
            Stretch(_manualResultText.rectTransform, 10f, 8f, 10f, 8f);
            _manualResultText.text = UiText("翻译结果将在这里显示。", "Translation will appear here.", "Здесь появится перевод.");

            var copySourceBtn = CreateRoundedButton(panelGo.transform, "ManualCopySource", "复制原文",
                Color.black, Color.black, 14, OnManualCopySourceClicked);
            FixedTopLeft(copySourceBtn.GetComponent<RectTransform>(), 10f, 326f, 190f, 48f);

            var copyResultBtn = CreateRoundedButton(panelGo.transform, "ManualCopyResult", "复制译文",
                Color.black, Color.black, 14, OnManualCopyResultClicked);
            FixedTopLeft(copyResultBtn.GetComponent<RectTransform>(), 210f, 326f, 210f, 48f);

            var closeBtn = CreateRoundedButton(panelGo.transform, "ManualTranslatorClose", "关闭",
                Color.black, Color.black, 14, OnManualTranslatorClicked);
            FixedTopLeft(closeBtn.GetComponent<RectTransform>(), 430f, 326f, 218f, 48f);

            panelGo.SetActive(false);
        }

        void BuildRightPanel(Transform parent)
        {
            var panelGo = new GameObject("RightPanel", typeof(RectTransform), typeof(Image));
            panelGo.transform.SetParent(parent, false);
            var bg = panelGo.GetComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0.001f);
            bg.raycastTarget = true;

            var rt = panelGo.GetComponent<RectTransform>();
            _rightPanelRt = rt;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(739.4f, 89.9f);
            rt.offsetMax = new Vector2(-39.7f, -43f);

            var scrollGo = new GameObject("ScrollView", typeof(RectTransform), typeof(ScrollRect));
            scrollGo.transform.SetParent(panelGo.transform, false);
            var scrollRt = scrollGo.GetComponent<RectTransform>();
            Stretch(scrollRt, 6f, 6f, 6f, 6f);

            var viewportGo = new GameObject("Viewport",
                typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            viewportGo.transform.SetParent(scrollGo.transform, false);
            var vpRt = viewportGo.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = new Vector2(0, 0);
            vpRt.offsetMax = new Vector2(-44f, 0f);

            var vpImg = viewportGo.GetComponent<Image>();
            vpImg.color = new Color(0f, 0f, 0f, 0.001f);
            vpImg.raycastTarget = true;

            var contentGo = new GameObject("Content",
                typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(viewportGo.transform, false);
            _messageContent = contentGo.GetComponent<RectTransform>();
            _messageContent.anchorMin = new Vector2(0f, 1f);
            _messageContent.anchorMax = new Vector2(1f, 1f);
            _messageContent.pivot = new Vector2(0.5f, 1f);
            _messageContent.offsetMin = _messageContent.offsetMax = Vector2.zero;

            var cv = contentGo.GetComponent<VerticalLayoutGroup>();
            cv.padding = new RectOffset(2, 4, 2, 2);
            cv.spacing = 3f;
            cv.childControlWidth = true;
            cv.childControlHeight = true;
            cv.childForceExpandWidth = true;
            cv.childForceExpandHeight = false;

            var ccsf = contentGo.GetComponent<ContentSizeFitter>();
            ccsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            ccsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

            var scrollbarGo = new GameObject("Scrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            scrollbarGo.transform.SetParent(scrollGo.transform, false);
            var sbRt = scrollbarGo.GetComponent<RectTransform>();
            sbRt.anchorMin = new Vector2(1, 0);
            sbRt.anchorMax = new Vector2(1, 1);
            sbRt.pivot = new Vector2(1, 0.5f);
            sbRt.offsetMin = new Vector2(-36f, 0f);
            sbRt.offsetMax = new Vector2(0f, 0f);

            var trackImg = scrollbarGo.GetComponent<Image>();
            trackImg.color = new Color(1f, 1f, 1f, 0.06f);

            var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleGo.transform.SetParent(scrollbarGo.transform, false);
            var handleImg = handleGo.GetComponent<Image>();
            handleImg.color = new Color(1f, 1f, 1f, 0.50f);
            var handleRt = handleGo.GetComponent<RectTransform>();
            handleRt.anchorMin = new Vector2(0.05f, 0);
            handleRt.anchorMax = new Vector2(0.95f, 1);
            handleRt.offsetMin = Vector2.zero;
            handleRt.offsetMax = Vector2.zero;

            var sb = scrollbarGo.GetComponent<Scrollbar>();
            sb.handleRect = handleRt;
            sb.targetGraphic = handleImg;
            sb.direction = Scrollbar.Direction.BottomToTop;
            sb.size = 0.3f;
            sb.value = 0f;
            _verticalScrollbar = sb;

            _scrollRect = scrollGo.GetComponent<ScrollRect>();
            _scrollRect.viewport = vpRt;
            _scrollRect.content = _messageContent;
            _scrollRect.verticalScrollbar = sb;
            _scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            _scrollRect.horizontal = false;
            _scrollRect.vertical = true;
            _scrollRect.movementType = ScrollRect.MovementType.Clamped;
            _scrollRect.scrollSensitivity = 30f;
        }
    }
}