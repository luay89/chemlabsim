// ChemLabSim v3 — "a new version is available", shown over the lab when the app opens
// Google Play is asked once at the start (AppUpdate.java). Only an app installed from Google Play
// gets an answer; offline, or anywhere else, nothing appears. "Update" opens Google Play's own
// update screen, "Later" closes the notice until the app is opened again.

using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChemLabSimV3.Views.Layout
{
    public class UpdateNotice : MonoBehaviour
    {
        private const string ReceiverName = "UpdateNotice";   // UnitySendMessage finds it by name
        private RectTransform host, notice;

        public bool Visible => notice != null;

        public static UpdateNotice Create(RectTransform parent)
        {
            var view = new GameObject(ReceiverName).AddComponent<UpdateNotice>();
            view.transform.SetParent(parent.root, false);
            view.host = parent;
            return view;
        }

        private void Start() => Call("check", gameObject.name);

        private void OnApplicationPause(bool paused)
        {
            if (!paused) Call("resume");
        }

        /// <summary>Called by AppUpdate.java with the version code Google Play offers.</summary>
        public void OnUpdateAvailable(string versionCode)
        {
            if (!Visible) Show();
        }

        public void Later()
        {
            if (notice != null) Destroy(notice.gameObject);
            notice = null;
        }

        private void UpdateNow()
        {
            Later();
            Call("start");
        }

        private static void Call(string method, params object[] args)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            // A device without Google Play must still open the lab.
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var update = new AndroidJavaClass("com.chemlabsim.app.AppUpdate");
                var all = new object[args.Length + 1];
                all[0] = activity;
                args.CopyTo(all, 1);
                update.CallStatic(method, all);
            }
            catch (AndroidJavaException e) { Debug.LogWarning("[UpdateNotice] " + method + ": " + e.Message); }
#endif
        }

        private void Show()
        {
            var shade = new GameObject("UpdateShade", typeof(RectTransform), typeof(Image));
            shade.layer = host.gameObject.layer;
            notice = (RectTransform)shade.transform;
            notice.SetParent(host, false);
            notice.SetAsLastSibling();
            notice.anchorMin = Vector2.zero;
            notice.anchorMax = Vector2.one;
            notice.offsetMin = Vector2.one * -200f;   // also behind a camera cut-out, outside the safe area
            notice.offsetMax = Vector2.one * 200f;
            shade.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);   // takes the taps meant for the lab

            var card = UiKit.Panel(notice, "UpdateCard", string.Empty);
            card.GetComponent<Image>().color = new Color(0.075f, 0.11f, 0.17f, 1f);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(380f, 0f);
            card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var layout = card.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(20, 20, 18, 18);
            layout.spacing = 12f;

            var title = card.Find("PanelTitle").GetComponent<TextMeshProUGUI>();
            title.fontSize = 20f;
            title.characterSpacing = 0f;
            title.alignment = TextAlignmentOptions.TopLeft;
            BilingualText.Set(title, "A new version is available", "يتوفر تحديث جديد");
            var body = UiKit.Text(card, "Body", 17f, LabTheme.TextColor);
            body.alignment = TextAlignmentOptions.TopLeft;
            BilingualText.Set(body, "Update ChemLabSim from Google Play to get the latest improvements.",
                                    "حدّث مختبر الكيمياء من Google Play للحصول على آخر التحسينات.");
            var row = UiKit.Row(card, "Buttons");
            row.GetComponent<LayoutElement>().preferredHeight = 48f;
            row.GetComponent<HorizontalLayoutGroup>().spacing = 10f;
            Button(row, "UpdateLater", "Later", "لاحقاً", LabTheme.ControlColor, Later);
            Button(row, "UpdateNow", "Update", "تحديث", LabTheme.Accent, UpdateNow);
        }

        private static void Button(RectTransform row, string name, string english, string arabic, Color colour, UnityEngine.Events.UnityAction onClick)
            => BilingualText.Set(UiKit.AddButton(row, name, string.Empty, colour, onClick).GetComponentInChildren<TextMeshProUGUI>(), english, arabic);
    }
}
