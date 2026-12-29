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

        private const float MusicGain = 0.55f;

        private AudioSource _oneShots;
        private AudioSource _music;
        private AudioSource _rolling;
        private AudioSource _wheels;
        private System.Threading.Tasks.Task<float[]> _songTask;
        private bool _wantMusic;
        private AudioClip _coin, _whistle, _clack, _chuff, _build, _remove, _error, _click, _song, _switch, _fanfare, _telegraph, _upgrade, _bell, _rumble;

        public bool Muted { get; private set; }

        private void Awake()
        {
            _oneShots = gameObject.AddComponent<AudioSource>();
            _oneShots.playOnAwake = false;

            // Own source, because the pitch changes from beat to beat.
            _wheels = gameObject.AddComponent<AudioSource>();
            _wheels.playOnAwake = false;

            _music = gameObject.AddComponent<AudioSource>();
            _music.playOnAwake = false;
            _music.loop = true;
            _music.volume = Profile.Music * MusicGain;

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
            _switch = Make("Switch", 0.2f, (t, _) => Env(t, 0.001f, 0.06f) * (Noise(rng) * 0.4f + Sine(420f, t) * 0.4f) + (t > 0.09f ? Env(t - 0.09f, 0.001f, 0.08f) * Sine(260f, t) * 0.6f : 0f));
            _telegraph = Make("Telegraph", 0.7f, (t, _) => Beep(t, 0f, 0.06f) + Beep(t, 0.12f, 0.06f) + Beep(t, 0.24f, 0.16f) + Beep(t, 0.48f, 0.06f));
            _upgrade = Make("Upgrade", 0.6f, (t, _) => (Bell(t, 0f, 523f) + Bell(t, 0.1f, 659f) + Bell(t, 0.2f, 784f)) * 0.3f);
            _bell = Make("Bell", 1.2f, (t, _) => (Bell(t, 0f, 880f) + Bell(t, 0.35f, 880f)) * 0.3f);
            _fanfare = Make("Fanfare", 2.4f, (t, _) => (Bell(t, 0f, 392f) + Bell(t, 0.18f, 523f) + Bell(t, 0.36f, 659f) + Bell(t, 0.54f, 784f) + Bell(t, 0.95f, 659f) + Bell(t, 1.13f, 1047f)) * 0.26f);
            float low = 0f;
            _rumble = Make("Rumble", 2f, (t, _) =>
            {
                low += (Noise(rng) - low) * 0.03f;
                return low * 2.2f * Mathf.Clamp01(Mathf.Min(t, 2f - t) * 12f + 0.55f);
            });
            _rolling = gameObject.AddComponent<AudioSource>();
            _rolling.playOnAwake = false;
            _rolling.loop = true;
            _rolling.clip = _rumble;
            _rolling.volume = 0f;
            _rolling.Play();

            // The song is two million samples; it is mixed off the main thread.
            _songTask = System.Threading.Tasks.Task.Run(MakeSong);
        }

        public void SetMuted(bool muted)
        {
            Muted = muted;
            AudioListener.volume = muted ? 0f : 1f;
        }

        public void ApplyVolumes() => _music.volume = Profile.Music * MusicGain;

        /// <summary>Wheel rumble that follows the speed of the train.</summary>
        public void Roll(float speed)
        {
            float target = Mathf.Clamp01(speed / 10f) * 0.5f * Profile.Effects;
            _rolling.volume = Mathf.MoveTowards(_rolling.volume, target, Time.unscaledDeltaTime);
            _rolling.pitch = 0.7f + speed * 0.05f;
        }

        private void Update()
        {
            if (_song == null && _songTask != null && _songTask.IsCompleted)
            {
                if (_songTask.IsFaulted) Debug.LogException(_songTask.Exception);
                else
                {
                    var data = _songTask.Result;
                    _song = AudioClip.Create("Steppe Song", data.Length, 1, Rate, false);
                    _song.SetData(data, 0);
                    _music.clip = _song;
                }
                _songTask = null;
            }
            if (_wantMusic && _song != null && !_music.isPlaying) _music.Play();
        }

        public void PlayMusic()
        {
            _wantMusic = true;
        }

        public void Coin() => Play(_coin, 0.9f);
        public void Whistle() => Play(_whistle, 0.8f);
        public void Clack(float speed) => Play(_clack, Mathf.Lerp(0.25f, 0.6f, speed / 12f), Random.Range(0.9f, 1.1f));
        public void Chuff(float speed) => Play(_chuff, Mathf.Lerp(0.15f, 0.45f, speed / 12f), Random.Range(0.85f, 1.1f));
        public void Build() => Play(_build, 0.8f);
        public void Remove() => Play(_remove, 0.7f);
        public void Error() => Play(_error, 0.6f);
        public void Click() => Play(_click, 0.5f);
        public void Load() => Play(_build, 0.6f);
        public void Switch() => Play(_switch, 0.8f);
        public void Fanfare() => Play(_fanfare, 1f);
        public void Telegraph() => Play(_telegraph, 0.45f);
        public void Upgrade() => Play(_upgrade, 0.9f);
        public void Bell() => Play(_bell, 0.7f);

        private void Play(AudioClip clip, float volume, float pitch = 1f)
        {
            if (clip == null) return;
            var source = pitch == 1f ? _oneShots : _wheels;
            source.pitch = pitch;
            source.PlayOneShot(clip, volume * Profile.Effects);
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
        private static float[] MakeSong()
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
                s += (b % 2 == 1 && tw < 0.05f ? (((i * 7919) % 1000) / 1000f - 0.5f) * Mathf.Exp(-tw * 60f) * 0.06f : 0f);

                data[i] = s;
            }

            return data;
        }

        private static float Beep(float t, float at, float length) => t >= at && t < at + length ? Sine(1150f, t) * 0.4f : 0f;
        private static float Bell(float t, float at, float f)
        {
            float s = t - at;
            return s < 0f ? 0f : Mathf.Exp(-s * 4f) * Mathf.Clamp01(s * 300f) * (Sine(f, s) + 0.4f * Sine(f * 2.01f, s) + 0.15f * Sine(f * 3.02f, s));
        }

        private static float Sine(float f, float t) => Mathf.Sin(2f * Mathf.PI * f * t);
        private static float Square(float f, float t) => Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * t));
        private static float Noise(System.Random rng) => (float)rng.NextDouble() * 2f - 1f;
        private static float Env(float t, float attack, float decay) => Mathf.Clamp01(t / attack) * Mathf.Exp(-t * 4.5f / decay);
    }
}
