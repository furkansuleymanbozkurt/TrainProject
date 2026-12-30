using Game.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Runtime
{
    /// <summary>Owns the canvas and hands the work to the HUD, the menus and the tutorial.</summary>
    public sealed class GameUI : MonoBehaviour
    {
        private RectTransform _root;
        private SteppeRailsGame _game;

        public Hud Hud { get; private set; }
        public Menus Menus { get; private set; }
        public Tutorial Tutorial { get; private set; }

        public void Init(SteppeRailsGame game)
        {
            _game = game;
            var go = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            _root = (RectTransform)go.transform;
            Menus = new Menus(game, _root);
        }

        public void OpenHud(bool tutorial)
        {
            CloseHud();
            Menus.CloseAll();
            Hud = new Hud(_game, _root);
            if (!tutorial) return;
            Tutorial = new Tutorial(_game, _root);
            Hud.HintOverride = "";
        }

        public void CloseHud()
        {
            Hud?.Destroy();
            Hud = null;
            Tutorial?.Destroy();
            Tutorial = null;
        }

        public void ShowHud(bool visible)
        {
            Hud?.SetVisible(visible);
            Tutorial?.SetVisible(visible);
        }

        public void Toast(string message) => Hud?.Toast(message);

        private void Update()
        {
            if (_game == null || _game.Session == null) return;
            Menus.Update();
            if (Hud == null || !_game.Running) return;
            if (Tutorial != null)
            {
                Tutorial.Update();
                if (!Tutorial.Active) Hud.HintOverride = null;
            }
            Hud.Update();
        }
    }
}
