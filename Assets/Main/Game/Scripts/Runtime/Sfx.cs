using UnityEngine;

namespace Game.Runtime
{
    /// <summary>
    /// All game sounds, synthesised at start-up so the project needs no audio files:
    /// coin, whistle, rail clack, steam chuff, build thunk, error buzz and a calm music loop.
    /// </summary>
    public sealed class Sfx : MonoBehaviour
    {
        private const int Rate = 44100;

        [SerializeField, Range(0f, 1f)] private float effectsVolume = 0.7f;
        [SerializeField, Range(0f, 1f)] private float musicVolume = 0.25f;

        private AudioSource _oneShots;
        private AudioSource _music;
        private AudioClip _coin, _whistle, _clack, _chuff, _build, _remove, _error, _click, _song;

        public bool Muted { get; private set; }

        private void Awake()
        {
            _oneShots = gameObject.AddComponent<AudioSource>();
            _oneShots.playOnAwake = false;

            _music = gameObject.AddComponent<AudioSource>();
            _music.playOnAwake = false;
            _music.loop = true;
            _music.volume = musicVolume;

            var rng = new System.Random(7);
            _coin = Make("Coin", 0.35f, (t, _) => Env(t, 0.005f, 0.3f) * (Square(t < 0.07f ? 988f : 1319f, t) * 0.35f));
            _whistle = Make("Whistle", 1.1f, (t, _) =>
            {
                float env = Env(t, 0.08f, 1.1f) * Mathf.Clamp01((1.1f - t) * 4f);
                float bend = 1f + 0.02f * Mathf.Sin(t * 30f);
                float tone = Sine(587f * bend, t) * 0.5f + Sine(740f * bend, t) * 0.35f + Sine(880f * bend, t) * 0.25f;
                return env * (tone * 0.6f + Noise(rng) * 0.12f);
            });
            _clack = Make("Clack", 0.12f, (t, _) => Env(t, 0.001f, 0.09f) * (Noise(rng) * 0.5f + Sine(180f, t) * 0.5f) * 0.8f);
            _chuff = Make("Chuff", 0.28f, (t, _) => Env(t, 0.01f, 0.26f) * Noise(rng) * 0.45f);
            _build = Make("Build", 0.22f, (t, _) => Env(t, 0.002f, 0.2f) * (Sine(140f - t * 200f, t) * 0.7f + Noise(rng) * 0.25f));
            _remove = Make("Remove", 0.25f, (t, _) => Env(t, 0.002f, 0.24f) * (Sine(300f - t * 600f, t) * 0.5f + Noise(rng) * 0.3f));
            _error = Make("Error", 0.25f, (t, _) => Env(t, 0.005f, 0.24f) * Square(110f, t) * 0.25f);
            _click = Make("Click", 0.05f, (t, _) => Env(t, 0.001f, 0.04f) * Sine(1600f, t) * 0.4f);
            _song = MakeSong();
        }

        public void SetMuted(bool muted)
        {
            Muted = muted;
            AudioListener.volume = muted ? 0f : 1f;
        }

        public void PlayMusic()
        {
            if (_music.isPlaying) return;
            _music.clip = _song;
            _music.Play();
        }

        public void Coin() => Play(_coin, 0.9f);
        public void Whistle() => Play(_whistle, 0.8f);
        public void Clack(float speed) => Play(_clack, Mathf.Lerp(0.25f, 0.6f, speed / 12f), Random.Range(0.9f, 1.1f));
        public void Chuff(float speed) => Play(_chuff, Mathf.Lerp(0.15f, 0.45f, speed / 12f), Random.Range(0.85f, 1.1f));
        public void Build() => Play(_build, 0.8f);
        public void Remove() => Play(_remove, 0.7f);
        public void Error() => Play(_error, 0.6f);
        public void Click() => Play(_click, 0.5f);

        private void Play(AudioClip clip, float volume, float pitch = 1f)
        {
            if (clip == null) return;
            _oneShots.pitch = pitch;
            _oneShots.PlayOneShot(clip, volume * effectsVolume);
        }

        private static AudioClip Make(string name, float seconds, System.Func<float, int, float> sample)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(sample((float)i / Rate, i), -1f, 1f);
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Slow pentatonic plucks over a soft drone: 16 bars that loop seamlessly.</summary>
        private static AudioClip MakeSong()
        {
            const float bpm = 84f;
            const int beats = 64;
            float beat = 60f / bpm;
            float length = beats * beat;
            int n = Mathf.CeilToInt(length * Rate);
            var data = new float[n];

            float[] scale = { 220f, 246.94f, 277.18f, 329.63f, 369.99f, 440f, 493.88f, 554.37f };
            int[] melody =
            {
                0, -1, 2, 3, 4, -1, 3, 2, 1, -1, 2, -1, 0, -1, -1, -1,
                3, -1, 4, 5, 4, -1, 3, 2, 3, -1, 1, -1, 2, -1, -1, -1,
                5, -1, 4, 3, 4, -1, 6, 5, 4, -1, 3, -1, 2, -1, 3, -1,
                4, -1, 3, 2, 1, -1, 2, 1, 0, -1, -1, -1, -1, -1, -1, -1,
            };
            float[] roots = { 110f, 110f, 146.83f, 123.47f };

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                int b = Mathf.Min(beats - 1, (int)(t / beat));
                float tb = t - b * beat;

                float s = 0f;
                int note = melody[b];
                if (note >= 0)
                {
                    float f = scale[note];
                    float env = Mathf.Exp(-tb * 3.2f) * Mathf.Clamp01(tb * 200f);
                    s += env * (Sine(f, t) * 0.6f + Sine(f * 2f, t) * 0.18f + Sine(f * 3f, t) * 0.06f) * 0.35f;
                }

                float root = roots[(b / 16) % roots.Length];
                float barT = t - (b / 16) * 16 * beat;
                float pad = Mathf.Clamp01(barT * 2f) * Mathf.Clamp01((16 * beat - barT) * 2f);
                s += pad * (Sine(root, t) * 0.12f + Sine(root * 1.5f, t) * 0.06f);

                // Soft brush on the off-beats, like wheels far away.
                float half = beat * 0.5f;
                float tw = t % half;
                s += (b % 2 == 1 && tw < 0.05f ? (Mathf.PerlinNoise(i * 0.37f, 0f) - 0.5f) * Mathf.Exp(-tw * 60f) * 0.06f : 0f);

                data[i] = s;
            }

            var clip = AudioClip.Create("Steppe Song", n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float Sine(float f, float t) => Mathf.Sin(2f * Mathf.PI * f * t);
        private static float Square(float f, float t) => Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * t));
        private static float Noise(System.Random rng) => (float)rng.NextDouble() * 2f - 1f;
        private static float Env(float t, float attack, float decay) => Mathf.Clamp01(t / attack) * Mathf.Exp(-t * 4.5f / decay);
    }
}
