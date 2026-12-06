using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace RecentPlayers
{
    /// <summary>
    /// Adds "Recent players" under the Esc menu's "Invite Friends", which opens a
    /// terminal-style list:
    ///
    ///   Recent players
    ///   > Name (5 minutes)
    ///
    /// Each player row is a clone of the game's own "Invite Friends" button, so it highlights
    /// exactly like the Esc menu buttons. Clicking a row opens that player's Steam profile.
    /// </summary>
    internal static class RecentPlayersMenu
    {
        private const string Prefix = "RecentPlayers_";
        private const float TitleScale = 1.0f;  // relative to the Esc menu's button font size
        private const float RowScale = 0.75f;
        private const float ScreenMargin = 24f;

        private static QuickMenuManager owner;
        private static Button template;          // the game's "Invite Friends" button
        private static GameObject mainButtons;   // its parent (Resume / Invite / Settings / Quit)
        private static RectTransform canvasRect; // top-level UI canvas
        private static GameObject panel;

        private static TMP_FontAsset font;
        private static float baseFontSize = 24f;
        private static Color textColor = Color.white;
        private static TMP_Text menuLabel;        // the "Invite Friends" label: source of every text setting
        private static float menuTextScale = 1f;  // its lossy (on-screen) scale
        private static bool loggedStyle;

        public static void Attach(QuickMenuManager qm)
        {
            if (qm == null || (owner == qm && panel != null)) return;
            owner = qm;
            panel = null;

            template = FindInviteButton(qm);
            if (template == null)
            {
                Mod.Log.LogWarning("Could not find the \"Invite Friends\" button; menu entry not added.");
                return;
            }
            mainButtons = template.transform.parent.gameObject;

            TMP_Text label = template.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                font = label.font;
                baseFontSize = label.fontSize;
                textColor = label.color;
            }

            Canvas[] canvases = template.GetComponentsInParent<Canvas>(true);
            canvasRect = canvases.Length > 0
                ? (RectTransform)canvases[canvases.Length - 1].transform
                : (RectTransform)mainButtons.transform.parent;

            // Menu entry directly under "Invite Friends", kept on one line.
            GameObject entry = Object.Instantiate(template.gameObject, template.transform.parent);
            entry.name = Prefix + "MenuEntry";
            entry.transform.SetSiblingIndex(template.transform.GetSiblingIndex() + 1);
            SetLabel(entry, EntryLabel(GetLabel(template.gameObject)));
            TMP_Text entryText = entry.GetComponentInChildren<TMP_Text>(true);
            if (entryText != null)
            {
                entryText.enableWordWrapping = false;
                entryText.overflowMode = TextOverflowModes.Overflow;
            }
            SetClick(entry, Show);
            MakeRoomBelow((RectTransform)template.transform, (RectTransform)entry.transform);

            panel = BuildPanel();
        }

        public static void Show()
        {
            if (panel == null) return;
            MatchMenuStyle(); // needs the main buttons still visible so their text is laid out
            Rebuild();
            panel.transform.SetAsLastSibling();
            panel.SetActive(true);
            PlacePanel(); // needs the main buttons still visible to measure them
            SetMainButtonsVisible(false);
            AddBackButton();
            AddVersionLabel();

            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        public static void Hide()
        {
            if (panel == null || !panel.activeSelf) return;
            panel.SetActive(false);
            if (backButton != null) Object.Destroy(backButton);
            backButton = null;
            if (versionLabel != null) Object.Destroy(versionLabel);
            versionLabel = null;
            SetMainButtonsVisible(true);
        }

        private static GameObject backButton;

        /// <summary>"> Back" sits where the Esc menu's bottom button (Quit) is, left edges lined up.</summary>
        private static void AddBackButton()
        {
            RectTransform bottom = null;
            float lowest = float.MaxValue;
            var corners = new Vector3[4];
            foreach (GameObject go in hiddenButtons)
            {
                Button b = go.GetComponentInChildren<Button>(true);
                if (b == null) continue;
                ((RectTransform)b.transform).GetWorldCorners(corners);
                if (corners[0].y < lowest) { lowest = corners[0].y; bottom = (RectTransform)b.transform; }
            }

            backButton = AddMenuButton("> Back", RowScale, Hide, mainButtons.transform);
            var rt = (RectTransform)backButton.transform;
            LayoutElement le = backButton.GetComponent<LayoutElement>();
            if (le != null) le.ignoreLayout = true; // in case the Esc buttons sit in a layout group
            rt.SetAsLastSibling();

            if (bottom == null) return;
            bottom.GetWorldCorners(corners);
            rt.anchorMin = bottom.anchorMin;
            rt.anchorMax = bottom.anchorMax;
            rt.pivot = new Vector2(0f, 0.5f);
            Vector3 pos = (corners[0] + corners[1]) * 0.5f; // left-middle of the bottom button

            // Mirror the top: leave the same gap between Back and the border's bottom edge as there is
            // between the border's top edge and the title.
            if (TryGetBorderBounds(out float borderBottom, out float borderTop) && panel.transform.childCount > 0)
            {
                var title = (RectTransform)panel.transform.GetChild(0);
                title.GetWorldCorners(corners);
                float gap = borderTop - corners[1].y;
                float halfHeight = rt.rect.height * rt.lossyScale.y * 0.5f;
                if (gap > 0f) pos.y = borderBottom + gap + halfHeight;
            }
            rt.position = pos;
        }

        private static GameObject versionLabel;
        private const float VersionScale = RowScale * 0.5f;
        private const string VersionAlpha = "#80"; // 50% transparent

        /// <summary>
        /// Small, semi-transparent "mod=ZacharyACoon_RecentPlayers_v{version}" in the border's
        /// bottom-right corner, the same distance in from the corner as the title is from the top.
        /// </summary>
        private static void AddVersionLabel()
        {
            TextMeshProUGUI tmp = AddText(mainButtons.transform, "", VersionScale);
            versionLabel = tmp.gameObject;
            versionLabel.name = Prefix + "Version";
            versionLabel.AddComponent<LayoutElement>().ignoreLayout = true; // in case the Esc buttons sit in a layout group
            tmp.horizontalAlignment = HorizontalAlignmentOptions.Right;
            tmp.text = $"<alpha={VersionAlpha}>mod=ZacharyACoon_RecentPlayers_v{Mod.Version}";

            var rt = (RectTransform)versionLabel.transform;
            rt.SetAsLastSibling();
            rt.pivot = new Vector2(1f, 0f);
            rt.sizeDelta = new Vector2(tmp.preferredWidth, tmp.preferredHeight);

            if (!TryGetBorderRect(out Vector3 min, out Vector3 max)) return;
            var corners = new Vector3[4];
            float gap = 0f;
            if (panel.transform.childCount > 0)
            {
                ((RectTransform)panel.transform.GetChild(0)).GetWorldCorners(corners);
                gap = max.y - corners[1].y;
            }
            if (gap <= 0f) gap = rt.rect.height * rt.lossyScale.y;
            rt.position = new Vector3(max.x - gap, min.y + gap, rt.position.z);
        }

        /// <summary>
        /// World-space top and bottom of the Esc menu's border: the visible graphics in the button panel
        /// that aren't part of a button.
        /// </summary>
        private static bool TryGetBorderBounds(out float bottom, out float top)
        {
            bool ok = TryGetBorderRect(out Vector3 min, out Vector3 max);
            bottom = min.y;
            top = max.y;
            return ok;
        }

        /// <summary>World-space corners (bottom-left, top-right) of the Esc menu's border.</summary>
        private static bool TryGetBorderRect(out Vector3 min, out Vector3 max)
        {
            min = new Vector3(float.MaxValue, float.MaxValue, 0f);
            max = new Vector3(float.MinValue, float.MinValue, 0f);
            var corners = new Vector3[4];
            foreach (Graphic g in mainButtons.GetComponentsInChildren<Graphic>(false))
            {
                if (!g.enabled || g.gameObject == versionLabel || g.GetComponentInParent<Button>() != null) continue;
                ((RectTransform)g.transform).GetWorldCorners(corners);
                foreach (Vector3 c in corners) // all four, in case a border piece is rotated
                {
                    min = Vector3.Min(min, c);
                    max = Vector3.Max(max, c);
                }
            }
            return max.y > min.y && max.x > min.x;
        }

        private static readonly List<GameObject> hiddenButtons = new List<GameObject>();

        /// <summary>
        /// Hides only the Esc menu's buttons, not their whole panel, so the panel's other graphics
        /// (the game's corner-bracket border) stay on screen around the Recent players list.
        /// </summary>
        private static void SetMainButtonsVisible(bool visible)
        {
            if (mainButtons == null) return;
            if (visible)
            {
                foreach (GameObject go in hiddenButtons)
                    if (go != null) go.SetActive(true);
                hiddenButtons.Clear();
                return;
            }

            foreach (Transform child in mainButtons.transform)
            {
                if (!child.gameObject.activeSelf || child.GetComponentInChildren<Button>(true) == null) continue;
                child.gameObject.SetActive(false);
                hiddenButtons.Add(child.gameObject);
            }
        }

        public static void RefreshIfOpen()
        {
            if (panel != null && panel.activeSelf) Rebuild();
        }

        // ---------- panel ----------

        private static GameObject BuildPanel()
        {
            var go = new GameObject(Prefix + "Panel", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(canvasRect, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); // top-left of the screen
            rt.pivot = new Vector2(0f, 1f);

            var layout = go.AddComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            layout.childScaleWidth = true;  // the cloned menu buttons may carry their own scale
            layout.childScaleHeight = true;
            layout.spacing = 4f;

            var fitter = go.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            go.SetActive(false);
            return go;
        }

        /// <summary>
        /// Reads the Esc menu's real on-screen text size: the label's laid-out font size (which already
        /// reflects auto-sizing) and the scale of the button container, which the panel then copies.
        /// </summary>
        private static void MatchMenuStyle()
        {
            TMP_Text label = template.GetComponentInChildren<TMP_Text>(true);
            menuLabel = label;
            if (label != null)
            {
                if (label.gameObject.activeInHierarchy) label.ForceMeshUpdate();
                if (label.fontSize > 0f) baseFontSize = label.fontSize;
                if (label.transform.lossyScale.y > 0f) menuTextScale = label.transform.lossyScale.y;
                font = label.font;
                textColor = label.color;
            }

            float canvasScale = canvasRect.lossyScale.y;
            float buttonsScale = mainButtons.transform.lossyScale.y;
            float s = canvasScale > 0f && buttonsScale > 0f ? buttonsScale / canvasScale : 1f;
            panel.transform.localScale = new Vector3(s, s, 1f);

            if (!loggedStyle && label != null)
            {
                loggedStyle = true;
                var lr = (RectTransform)label.transform;
                var br = (RectTransform)template.transform;
                Mod.Log.LogInfo(
                    $"Esc menu text: \"{label.text}\" size={label.fontSize} auto={label.enableAutoSizing} " +
                    $"style={(label.textStyle != null ? label.textStyle.name + " " + label.textStyle.styleOpeningDefinition : "none")} " +
                    $"rich={label.richText} align={label.alignment} labelScale={lr.lossyScale.y} buttonScale={br.lossyScale.y} " +
                    $"canvasScale={canvasScale} labelRect={lr.rect} buttonRect={br.rect} transition={template.transition}");
            }
        }

        /// <summary>
        /// Gives text the Esc menu label's exact look: font, material, TMP style (the game's style adds the
        /// orange colour, bold and size), at <paramref name="scale"/> times its on-screen size.
        /// </summary>
        private static void ApplyMenuLook(TMP_Text tmp, float scale)
        {
            if (menuLabel != null && tmp != menuLabel)
            {
                tmp.font = menuLabel.font;
                tmp.fontSharedMaterial = menuLabel.fontSharedMaterial;
                tmp.fontStyle = menuLabel.fontStyle;
                tmp.characterSpacing = menuLabel.characterSpacing;
                tmp.color = menuLabel.color;
                tmp.styleSheet = menuLabel.styleSheet;
                tmp.textStyle = menuLabel.textStyle;
            }
            else if (font != null) tmp.font = font;

            tmp.richText = true; // the game's style is rich-text markup; usernames are protected with <noparse>
            tmp.enableAutoSizing = false;
            tmp.enableWordWrapping = false;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.horizontalAlignment = HorizontalAlignmentOptions.Left;

            float own = tmp.transform.lossyScale.y;
            tmp.fontSize = baseFontSize * scale * (own > 0f ? menuTextScale / own : 1f);
        }

        /// <summary>Shows a username literally, even if it contains rich-text tags.</summary>
        private static string Literal(string s) =>
            "<noparse>" + Regex.Replace(s ?? "", "</?noparse>", "", RegexOptions.IgnoreCase) + "</noparse>";

        /// <summary>Puts the panel's top-left where the menu buttons start, kept on screen.</summary>
        private static void PlacePanel()
        {
            var corners = new Vector3[4];
            float top = float.MinValue, left = float.MaxValue;

            foreach (Transform child in mainButtons.transform)
            {
                if (!child.gameObject.activeInHierarchy || child.GetComponent<Button>() == null) continue;
                ((RectTransform)child).GetWorldCorners(corners); // [1] = top-left
                Vector3 p = canvasRect.InverseTransformPoint(corners[1]);
                top = Mathf.Max(top, p.y);
                left = Mathf.Min(left, p.x);
            }

            Rect r = canvasRect.rect;
            if (top == float.MinValue) // nothing measurable; fall back to a fixed corner
            {
                top = r.yMax - ScreenMargin * 4f;
                left = r.xMin + ScreenMargin * 2f;
            }

            // Line up with the menu buttons horizontally, but start at the top of the screen so the
            // whole list has room. If it still doesn't fit, shrink the panel until it does.
            var rt = (RectTransform)panel.transform;
            float x = Mathf.Max(left - r.xMin, ScreenMargin);
            float y = -ScreenMargin * 2f;
            rt.anchoredPosition = new Vector2(x, y);

            LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            float available = r.height - ScreenMargin * 4f;
            float height = rt.rect.height * rt.localScale.y;
            if (height > available && height > 0f)
                rt.localScale *= available / height;
        }

        private static void Rebuild()
        {
            for (int i = panel.transform.childCount - 1; i >= 0; i--)
            {
                GameObject child = panel.transform.GetChild(i).gameObject;
                child.SetActive(false); // drop out of layout now; Destroy happens end of frame
                Object.Destroy(child);
            }

            AddText(panel.transform, "Recent players", TitleScale);

            IReadOnlyList<RecentPlayer> players = Mod.Store.Players; // already most-recent-first
            if (players.Count == 0)
                AddText(panel.transform, "> No recent players yet", RowScale);

            // Everyone in your current game first, then the rest; each group most recent first.
            HashSet<ulong> present = Presence.Current();
            var here = new List<RecentPlayer>();
            var gone = new List<RecentPlayer>();
            foreach (RecentPlayer p in players)
                (ulong.TryParse(p.steamId, out ulong id) && present.Contains(id) ? here : gone).Add(p);

            foreach (RecentPlayer p in here) AddPlayerRow(p, true);
            foreach (RecentPlayer p in gone) AddPlayerRow(p, false);
        }

        private static void AddPlayerRow(RecentPlayer player, bool inLobby)
        {
            string ago = inLobby ? "now" : TimeAgo(player.lastSeenUtc);
            string name = Literal(player.username);
            // Time is 75% of the username's size. The game's style sets the username to 1.17em, so 75% is 0.8775em.
            string time = ago == null ? "" : $" <size=0.8775em>({ago})</size>";
            AddMenuButton($"> {name}{time}", RowScale, () => OpenProfile(player));
        }

        // ---------- UI building blocks ----------

        /// <summary>
        /// A copy of the game's "Invite Friends" button, so the whole row gets the Esc menu's own
        /// highlight/press look. Only the text, its scale, its width and the click handler are changed.
        /// </summary>
        private static GameObject AddMenuButton(string text, float scale, UnityAction onClick, Transform parent = null)
        {
            var templateRect = (RectTransform)template.transform;
            GameObject go = Object.Instantiate(template.gameObject, parent != null ? parent : panel.transform, false);
            go.name = Prefix + "Button";
            go.SetActive(true);

            // Shrink the whole button (text and highlight together) rather than its font size:
            // the button's animator can drive the text, but not the transform scale.
            go.transform.localScale = templateRect.localScale * scale;

            // The game fades the real Invite Friends button when you can't invite; don't inherit that.
            foreach (CanvasGroup cg in go.GetComponentsInChildren<CanvasGroup>(true))
            {
                cg.alpha = 1f;
                cg.interactable = true;
                cg.blocksRaycasts = true;
            }

            Button button = go.GetComponent<Button>();
            button.interactable = true;
            SetClick(go, onClick);

            TMP_Text label = go.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                ApplyMenuLook(label, scale); // at this scale the font size comes out as the menu's own
                label.text = text;
            }

            // Same width as the menu's own buttons (and their highlight); longer text just overflows.
            LayoutElement le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            le.ignoreLayout = false;
            le.minWidth = templateRect.rect.width;
            le.preferredWidth = templateRect.rect.width;
            le.minHeight = le.preferredHeight = templateRect.rect.height;
            le.flexibleWidth = le.flexibleHeight = -1f;
            return go;
        }

        private static TextMeshProUGUI AddText(Transform parent, string text, float scale)
        {
            var go = new GameObject(Prefix + "Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);

            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.color = textColor;
            ApplyMenuLook(tmp, scale);
            tmp.raycastTarget = false;
            tmp.text = text;
            return tmp;
        }

        // ---------- actions ----------

        private static void OpenProfile(RecentPlayer player)
        {
            if (!ulong.TryParse(player.steamId, out ulong id)) return;
            try
            {
                if (Steamworks.SteamClient.IsValid && Steamworks.SteamUtils.IsOverlayEnabled)
                {
                    Steamworks.SteamFriends.OpenUserOverlay(id, "steamid");
                    return;
                }
            }
            catch (Exception e)
            {
                Mod.Log.LogWarning($"Steam overlay unavailable: {e.Message}");
            }
            Application.OpenURL("https://steamcommunity.com/profiles/" + id);
        }

        /// <summary>"30 seconds", "5 minutes", "1 hour" ("3 days" past 24 hours); null if unknown.</summary>
        private static string TimeAgo(string isoUtc)
        {
            if (!DateTime.TryParse(isoUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime seen))
                return null;

            TimeSpan ago = DateTime.UtcNow - seen.ToUniversalTime();
            if (ago.TotalMinutes < 1) return Plural(Math.Max(0, (int)ago.TotalSeconds), "second");
            if (ago.TotalHours < 1) return Plural((int)ago.TotalMinutes, "minute");
            if (ago.TotalDays < 1) return Plural((int)ago.TotalHours, "hour");
            return Plural((int)ago.TotalDays, "day");
        }

        private static string Plural(int n, string unit) => $"{n} {unit}{(n == 1 ? "" : "s")}";

        // ---------- helpers ----------

        private static Button FindInviteButton(QuickMenuManager qm)
        {
            GameObject container = Traverse.Create(qm).Field("menuContainer").GetValue<GameObject>();
            Transform root = container != null ? container.transform : qm.transform;
            return Search(root.GetComponentsInChildren<Button>(true))
                   ?? Search(Object.FindObjectsOfType<Button>(true));
        }

        private static Button Search(IEnumerable<Button> buttons)
        {
            foreach (Button b in buttons)
            {
                if (b == null || b.name.StartsWith(Prefix)) continue;
                string label = GetLabel(b.gameObject);
                if (label != null && label.IndexOf("invite", StringComparison.OrdinalIgnoreCase) >= 0)
                    return b;
            }
            return null;
        }

        /// <summary>"> Invite Friends" -> "> Recent players", keeping the game's prefix.</summary>
        private static string EntryLabel(string original)
        {
            const string pattern = @"invite\s+friends";
            if (original == null || !Regex.IsMatch(original, pattern, RegexOptions.IgnoreCase))
                return "Recent players";

            return Regex.Replace(original, pattern, "Recent players", RegexOptions.IgnoreCase);
        }

        /// <summary>If the buttons aren't in a layout group, shift everything below Invite Friends down one slot.</summary>
        private static void MakeRoomBelow(RectTransform anchor, RectTransform inserted)
        {
            Transform parent = anchor.parent;
            if (parent.GetComponent<LayoutGroup>() != null) return;

            float y = anchor.anchoredPosition.y;
            float step = 0f;
            var below = new List<RectTransform>();

            foreach (Transform child in parent)
            {
                if (child == anchor || child == inserted || child.GetComponent<Button>() == null) continue;
                var rt = (RectTransform)child;
                if (rt.anchoredPosition.y >= y) continue;
                below.Add(rt);
                float gap = y - rt.anchoredPosition.y;
                if (step == 0f || gap < step) step = gap;
            }
            if (step == 0f) step = anchor.rect.height * 1.2f;

            inserted.anchoredPosition = anchor.anchoredPosition - new Vector2(0f, step);
            foreach (RectTransform rt in below) rt.anchoredPosition -= new Vector2(0f, step);
        }

        private static string GetLabel(GameObject go) => go.GetComponentInChildren<TMP_Text>(true)?.text;

        private static void SetLabel(GameObject go, string text)
        {
            TMP_Text tmp = go.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null) tmp.text = text;
        }

        /// <summary>Replace (not append to) a cloned button's click handlers, including inspector-set ones.</summary>
        private static void SetClick(GameObject go, UnityAction onClick)
        {
            Button button = go.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            if (onClick != null) button.onClick.AddListener(onClick);
            else button.interactable = false;
        }
    }
}
