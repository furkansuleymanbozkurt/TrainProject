using Game.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Runtime
{
    /// <summary>Title, level choice, pause, settings and results.</summary>
    public sealed class Menus
    {
        private readonly IronCaravanGame _game;
        private readonly RectTransform _root;
        private RectTransform _title, _levels, _pause, _settings, _end;
        private readonly Image[] _endStars = new Image[3];
        private float _endShown;
        private int _endStarCount;
        private int _starsPlayed;
        private RectTransform _settingsBack;

        public Menus(IronCaravanGame game, RectTransform parent)
        {
            _game = game;
            _root = Ui.Rect("Menus", parent);
            Ui.Stretch(_root);
        }

        public bool SettingsOpen => _settings != null;
        public bool LevelsOpen => _levels != null;

        private static void Drop(ref RectTransform screen)
        {
            if (screen != null) Object.Destroy(screen.gameObject);
            screen = null;
        }

        public void CloseAll()
        {
            Drop(ref _title);
            Drop(ref _levels);
            Drop(ref _pause);
            Drop(ref _settings);
            Drop(ref _end);
        }

        private RectTransform Screen(string name, float dim)
        {
            var rt = Ui.Box(name, _root, new Color(0.08f, 0.05f, 0.03f, dim), 0);
            Ui.Stretch(rt);
            return rt;
        }

        private Button Big(Transform parent, string label, float y, UnityEngine.Events.UnityAction action, Color? color = null, float width = 380f)
        {
            var b = Ui.MakeButton(parent, label, 30, () => { _game.Sfx.Click(); action(); }, out _, color);
            return Ui.Put(b, Ui.Top, 0f, y, width, 66f);
        }

        // ----- title -----

        public void ShowTitle()
        {
            CloseAll();
            _title = Screen("Title", 0f);
            _title.GetComponent<Image>().raycastTarget = false;

            var side = Ui.Box("Side", _title, new Color(0.1f, 0.065f, 0.045f, 0.9f), 0);
            side.anchorMin = Vector2.zero;
            side.anchorMax = new Vector2(0f, 1f);
            side.pivot = new Vector2(0f, 0.5f);
            side.sizeDelta = new Vector2(620f, 0f);
            side.anchoredPosition = Vector2.zero;
            var line = Ui.Box("Line", side, Ui.Edge, 0);
            line.anchorMin = new Vector2(1f, 0f);
            line.anchorMax = Vector2.one;
            line.sizeDelta = new Vector2(4f, 0f);

            var head = Ui.Label(side, "IRON\nCARAVAN", 96, TextAnchor.UpperCenter, Ui.Gold, false, true);
            head.lineSpacing = 0.82f;
            Ui.Shade(head, 4f);
            Ui.Put(head, Ui.Top, 0f, -96f, 600f, 220f);
            Ui.Put(Ui.Label(side, "Rayı döşe, yükü taşı, bozkırı birleştir.", 26, TextAnchor.MiddleCenter, Ui.Muted), Ui.Top, 0f, -322f, 560f, 40f);

            float y = -420f;
            var save = Profile.LoadRun();
            if (save != null && _game.HasLevel(save.level))
            {
                Big(side, "Devam Et", y, () => _game.ContinueRun(), Ui.Good);
                y -= 82f;
            }
            Big(side, Profile.TutorialDone ? "Bölümler" : "Yolculuğa Başla", y, () => { if (Profile.TutorialDone) ShowLevels(); else _game.StartLevel(0); });
            y -= 82f;
            if (!Profile.TutorialDone)
            {
                Big(side, "Bölümler", y, ShowLevels, Ui.Quiet);
                y -= 82f;
            }
            Big(side, "Ayarlar", y, () => ShowSettings(_title), Ui.Quiet);
            Big(side, "Çıkış", y - 82f, () => _game.Quit(), Ui.Quiet);
            Ui.Put(Ui.Label(side, $"Sürüm {Application.version}", 18, TextAnchor.MiddleCenter, Ui.Muted), Ui.Bottom, 0f, 18f, 400f, 26f);
        }

        // ----- levels -----

        public static bool Unlocked(LevelSource[] levels, int i)
        {
            if (levels[i].endless) return Profile.Stars(levels[Mathf.Min(1, levels.Length - 1)].id) > 0;
            return i == 0 || Profile.Stars(levels[i - 1].id) > 0;
        }

        public void ShowLevels()
        {
            CloseAll();
            _levels = Screen("Levels", 0.72f);
            Ui.Put(Ui.Label(_levels, "Bölümler", 60, TextAnchor.MiddleCenter, Ui.Gold, false, true), Ui.Top, 0f, -60f, 800f, 80f);
            var levels = LevelCatalogAsset.Levels;
            for (int i = 0; i < levels.Length; i++) LevelCard(levels, i);
            var back = Ui.MakeButton(_levels, "Geri", 28, () => { _game.Sfx.Click(); ShowTitle(); }, out _, Ui.Quiet);
            Ui.Put(back, Ui.Bottom, 0f, 40f, 260f, 62f);
        }

        private void LevelCard(LevelSource[] levels, int i)
        {
            var level = levels[i];
            bool open = Unlocked(levels, i);
            var card = Ui.Card(level.name, _levels, open ? Ui.Panel : new Color(0.16f, 0.14f, 0.13f, 0.92f));
            Ui.Put(card, Ui.Center, (i % 3 - 1) * 480f, 150f - (i / 3) * 350f, 456f, 326f);

            Ui.Put(Ui.Label(card, level.endless ? level.name : $"{i + 1}. {level.name}", 30, TextAnchor.MiddleLeft, open ? Ui.Gold : Ui.Muted, false, true), Ui.TopLeft, 24f, -20f, 410f, 40f);
            Ui.Put(Ui.Label(card, level.intro, 21, TextAnchor.UpperLeft, open ? Ui.Text : Ui.Muted), Ui.TopLeft, 24f, -68f, 408f, 86f);
            Ui.Put(Ui.Label(card, level.endless ? $"{level.cities.Length} şehir" : $"{level.cities.Length} şehir  ·  hedef {level.targetMoney} altın", 21, TextAnchor.MiddleLeft, Ui.Muted), Ui.TopLeft, 24f, -162f, 408f, 30f);

            if (!open)
            {
                Ui.Put(Ui.Icon(card, "lock", Ui.Muted), Ui.Bottom, 0f, 54f, 48f, 48f);
                Ui.Put(Ui.Label(card, level.endless ? $"Açmak için {levels[1].name} bölümünü bitir" : "Açmak için önceki bölümü bitir", 19, TextAnchor.MiddleCenter, Ui.Muted), Ui.Bottom, 0f, 20f, 420f, 28f);
                return;
            }

            if (!level.endless)
            {
                int stars = Profile.Stars(level.id);
                for (int s = 0; s < 3; s++) Ui.Put(Ui.Icon(card, "star", s < stars ? Ui.Gold : new Color(1f, 1f, 1f, 0.14f)), Ui.BottomLeft, 24f + s * 46f, 78f, 42f, 42f);
                string time = Profile.Best(level.id) > 0f ? $"En iyi {Ui.Time(Profile.Best(level.id))}" : $"3 yıldız: {Ui.Time(level.goldTime)}";
                Ui.Put(Ui.Label(card, time, 21, TextAnchor.MiddleRight, Ui.Muted), Ui.BottomRight, -24f, 84f, 220f, 30f);
            }
            var play = Ui.MakeButton(card, "Oyna", 26, () => { _game.Sfx.Click(); _game.StartLevel(i); }, out _);
            Ui.Put(play, Ui.Bottom, 0f, 16f, 408f, 54f);
        }

        // ----- pause and settings -----

        public void ShowPause()
        {
            CloseAll();
            _pause = Screen("Pause", 0.6f);
            var box = Ui.Put(Ui.Card("Box", _pause), Ui.Center, 0f, 0f, 520f, 560f);
            Ui.Put(Ui.Label(box, "Mola", 52, TextAnchor.MiddleCenter, Ui.Gold, false, true), Ui.Top, 0f, -30f, 480f, 70f);
            Big(box, "Devam", -130f, () => _game.Resume(), Ui.Good);
            Big(box, "Bölümü Yeniden Başlat", -212f, () => _game.Restart(), Ui.Quiet);
            Big(box, "Ayarlar", -294f, () => ShowSettings(_pause), Ui.Quiet);
            Big(box, "Kaydet ve Menüye Dön", -376f, () => _game.ToMenu(), Ui.Quiet);
            Ui.Put(Ui.Label(box, "W sür · S fren/geri · T lokomotifi çevir · F takip · H düdük\nSağ tuşla sürükle: harita · Tekerlek: yakınlaş · Tab: hız", 19, TextAnchor.MiddleCenter, Ui.Muted), Ui.Bottom, 0f, 22f, 500f, 60f);
        }

        public void ShowSettings(RectTransform back)
        {
            _settingsBack = back;
            back.gameObject.SetActive(false);
            _settings = Screen("Settings", 0.6f);
            var box = Ui.Put(Ui.Card("Box", _settings), Ui.Center, 0f, 0f, 640f, 590f);
            Ui.Put(Ui.Label(box, "Ayarlar", 48, TextAnchor.MiddleCenter, Ui.Gold, false, true), Ui.Top, 0f, -28f, 600f, 64f);
            Slider(box, "Müzik", -124f, Profile.Music, v => { Profile.Music = v; _game.Sfx.ApplyVolumes(); });
            Slider(box, "Efektler", -194f, Profile.Effects, v => Profile.Effects = v);
            Toggle(box, "Tam ekran", -268f, () => UnityEngine.Screen.fullScreen, v => UnityEngine.Screen.fullScreen = v);
            Toggle(box, "Durakta otomatik yavaşla", -336f, () => Profile.Assist, v => { Profile.Assist = v; if (_game.Session != null) _game.Session.StationAssist = v; });
            Toggle(box, "Eğitimi yeniden göster", -404f, () => !Profile.TutorialDone, v => Profile.TutorialDone = !v);
            Big(box, "Tamam", -496f, CloseSettings);
        }

        public void CloseSettings()
        {
            Profile.Save();
            Drop(ref _settings);
            if (_settingsBack != null) _settingsBack.gameObject.SetActive(true);
        }

        private static void Slider(RectTransform parent, string label, float y, float value, UnityEngine.Events.UnityAction<float> changed)
        {
            Ui.Put(Ui.Label(parent, label, 26), Ui.TopLeft, 50f, y, 200f, 50f);
            var root = Ui.Put(Ui.Rect("Slider", parent), Ui.TopRight, -50f, y - 10f, 320f, 30f);
            var back = Ui.Box("Back", root, new Color(0f, 0f, 0f, 0.5f), 6);
            back.anchorMin = new Vector2(0f, 0.3f);
            back.anchorMax = new Vector2(1f, 0.7f);
            back.offsetMin = back.offsetMax = Vector2.zero;
            var area = Ui.Rect("Area", root);
            area.anchorMin = new Vector2(0f, 0.3f);
            area.anchorMax = new Vector2(1f, 0.7f);
            area.offsetMin = area.offsetMax = Vector2.zero;
            var fill = Ui.Box("Fill", area, Ui.Active, 6);
            fill.sizeDelta = Vector2.zero;
            var handleArea = Ui.Rect("Handle Area", root);
            Ui.Stretch(handleArea);
            var handle = Ui.Icon(handleArea, "disc", Ui.Text);
            handle.raycastTarget = true;
            handle.rectTransform.sizeDelta = new Vector2(30f, 0f);

            var slider = root.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.value = value;
            slider.onValueChanged.AddListener(changed);
        }

        private void Toggle(RectTransform parent, string label, float y, System.Func<bool> get, System.Action<bool> set)
        {
            Ui.Put(Ui.Label(parent, label, 26), Ui.TopLeft, 50f, y, 360f, 50f);
            bool value = get();
            Text text = null;
            Button button = null;
            void Paint()
            {
                text.text = value ? "Açık" : "Kapalı";
                button.GetComponent<Image>().color = value ? Ui.Good : Ui.Quiet;
            }
            button = Ui.MakeButton(parent, "", 24, () => { value = !value; set(value); Paint(); _game.Sfx.Click(); }, out text);
            Ui.Put(button, Ui.TopRight, -50f, y, 140f, 50f);
            Paint();
        }

        // ----- results -----

        public void ShowEnd(SessionState state, int stars, bool hasNext)
        {
            CloseAll();
            var s = _game.Session;
            bool won = state == SessionState.Won;
            _end = Screen("End", 0.62f);
            var box = Ui.Put(Ui.Card("Box", _end), Ui.Center, 0f, 0f, 820f, won && hasNext ? 562f : 484f);
            Ui.Put(Ui.Label(box, won ? "Bozkır Bağlandı!" : "Kasa Boşaldı", 58, TextAnchor.MiddleCenter, won ? Ui.Gold : Ui.Bad, false, true), Ui.Top, 0f, -34f, 780f, 76f);

            _endStarCount = won ? stars : 0;
            _starsPlayed = 0;
            _endShown = Time.unscaledTime;
            if (won)
                for (int i = 0; i < 3; i++)
                {
                    float size = i == 1 ? 132f : 108f;
                    Ui.Put(Ui.Icon(box, "star", new Color(1f, 1f, 1f, 0.12f)), Ui.Top, (i - 1) * 140f, i == 1 ? -122f : -140f, size, size);
                    _endStars[i] = Ui.Put(Ui.Icon(box, "star", Ui.Gold), Ui.Top, (i - 1) * 140f, i == 1 ? -122f : -140f, size, size);
                    _endStars[i].transform.localScale = Vector3.zero;
                }
            else Ui.Put(Ui.Label(box, "Trenin ve kasan boş kaldı. Uzun hat döşemeden önce\nbirkaç kârlı sefer yapmayı dene.", 26, TextAnchor.MiddleCenter), Ui.Top, 0f, -140f, 760f, 100f);

            string next = won && stars < 3 ? $"  ·  3 yıldız için {Ui.Time(s.Level.GoldTime)}" : "";
            Ui.Put(Ui.Label(box, $"Süre <color=#FFCF5C>{Ui.Time(s.Elapsed)}</color>{next}\nKazanç <color=#FFCF5C>{s.Earned}</color>  ·  Yolcu <color=#FFCF5C>{s.Delivered}</color>  ·  Sipariş <color=#FFCF5C>{s.ContractsDone}</color>  ·  Şehir <color=#FFCF5C>{s.ConnectedCount}/{s.Cities.Length}</color>", 26, TextAnchor.MiddleCenter), Ui.Top, 0f, -276f, 780f, 90f);

            float y = -392f;
            if (won && hasNext)
            {
                Big(box, "Sonraki Bölüm", y, () => _game.NextLevel(), Ui.Good, 460f);
                y -= 80f;
            }
            var again = Ui.MakeButton(box, "Yeniden Oyna", 25, () => { _game.Sfx.Click(); _game.Restart(); }, out _, won ? Ui.Quiet : Ui.Button);
            var menu = Ui.MakeButton(box, "Menü", 25, () => { _game.Sfx.Click(); _game.ToMenu(); }, out _, Ui.Quiet);
            if (won)
            {
                var stay = Ui.MakeButton(box, "Bu haritada kal", 25, () => { _game.Sfx.Click(); _game.PlayOn(); }, out _, Ui.Quiet);
                Ui.Put(again, Ui.Top, -250f, y, 236f, 60f);
                Ui.Put(stay, Ui.Top, 0f, y, 236f, 60f);
                Ui.Put(menu, Ui.Top, 250f, y, 236f, 60f);
            }
            else
            {
                Ui.Put(again, Ui.Top, -130f, y, 240f, 60f);
                Ui.Put(menu, Ui.Top, 130f, y, 240f, 60f);
            }
        }

        public void Update()
        {
            if (_end == null) return;
            float t = Time.unscaledTime - _endShown - 0.35f;
            for (int i = 0; i < _endStarCount; i++)
            {
                float a = Mathf.Clamp01((t - i * 0.4f) / 0.3f);
                if (a > 0f && _starsPlayed <= i)
                {
                    _starsPlayed = i + 1;
                    _game.Sfx.Bell();
                }
                float over = 1.70158f, b = a - 1f;
                _endStars[i].transform.localScale = a <= 0f ? Vector3.zero : Vector3.one * (1f + (over + 1f) * b * b * b + over * b * b);
            }
        }
    }
}
