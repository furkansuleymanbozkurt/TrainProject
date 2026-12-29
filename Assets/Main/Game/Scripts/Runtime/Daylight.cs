using UnityEngine;

namespace Game.Runtime
{
    /// <summary>Lets the sun wander from morning to a golden evening and back. Never dark: the map must stay readable.</summary>
    public sealed class Daylight : MonoBehaviour
    {
        [SerializeField] private Light sun;
        [SerializeField, Min(10f)] private float period = 300f;
        [SerializeField] private Gradient sunColor;
        [SerializeField] private Gradient skyColor;
        [SerializeField] private Vector2 yaw = new Vector2(-62f, -8f);
        [SerializeField] private Vector2 pitch = new Vector2(56f, 34f);
        [SerializeField] private Vector2 intensity = new Vector2(1.55f, 1.25f);

        private float _time;

        private void Update()
        {
            if (sun == null) return;
            _time += Time.deltaTime;
            float t = 0.5f - 0.5f * Mathf.Cos(_time / period * Mathf.PI * 2f);
            sun.color = sunColor.Evaluate(t);
            sun.intensity = Mathf.Lerp(intensity.x, intensity.y, t);
            sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(pitch.x, pitch.y, t), Mathf.Lerp(yaw.x, yaw.y, t), 0f);
            RenderSettings.ambientSkyColor = skyColor.Evaluate(t);
        }

        public void Setup(Light light, Gradient sunGradient, Gradient skyGradient)
        {
            sun = light;
            sunColor = sunGradient;
            skyColor = skyGradient;
        }
    }
}
