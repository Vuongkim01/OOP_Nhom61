using System;
using System.Collections.Generic;
using TamQuoc.Application;
using TamQuoc.Core;
using UnityEngine;

namespace TamQuoc.Presentation
{
    /// <summary>
    /// Procedural SFX synthesizer (zero external audio files required) using wooden/percussion
    /// envelopes and East Asian pentatonic motifs suited to the Three Kingdoms theme.
    /// </summary>
    internal static class GameSoundBank
    {
        private const int SampleRate = 44100;
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        public static AudioClip Click => Get("click", () => MakeToneSequence("Click", new[] { (720f, 0.045f, 0.14f) }, 0.3f));
        public static AudioClip Buy => Get("buy", () => MakeToneSequence("Buy", new[] { (880f, 0.07f, 0.16f), (1318.5f, 0.11f, 0.15f) }, 0.25f));
        public static AudioClip Roll => Get("roll", () => MakeToneSequence("Roll", new[] { (587.33f, 0.055f, 0.13f), (783.99f, 0.055f, 0.13f), (880f, 0.08f, 0.14f) }, 0.2f));
        public static AudioClip PlayCard => Get("play", () => MakeImpact("PlayCard", 0.12f, 220f, 95f, 0.18f, 0.06f));
        public static AudioClip Attack => Get("attack", () => MakeImpact("Attack", 0.20f, 260f, 65f, 0.26f, 0.18f));
        public static AudioClip ShieldBreak => Get("shield", () => MakeChord("ShieldBreak", 0.26f, new[] { 1174.66f, 1479.98f, 1760f }, 0.13f));
        public static AudioClip Heal => Get("heal", () => MakeToneSequence("Heal", new[]
        {
            (587.33f, 0.08f, 0.12f),
            (783.99f, 0.08f, 0.13f),
            (880.00f, 0.08f, 0.13f),
            (1174.66f, 0.14f, 0.14f)
        }, 0.18f));
        public static AudioClip Trap => Get("trap", () => MakeToneSequence("Trap", new[] { (440f, 0.09f, 0.20f), (622.25f, 0.18f, 0.20f) }, 0.45f));
        public static AudioClip Equip => Get("equip", () => MakeChord("Equip", 0.30f, new[] { 659.25f, 987.77f, 1318.5f }, 0.16f));
        public static AudioClip Death => Get("death", () => MakeImpact("Death", 0.28f, 145f, 46f, 0.24f, 0.10f));
        public static AudioClip Boss => Get("boss", () => MakeImpact("Boss", 0.42f, 130f, 52f, 0.30f, 0.12f));
        public static AudioClip Victory => Get("victory", () => MakeToneSequence("Victory", new[]
        {
            (587.33f, 0.11f, 0.15f),
            (659.25f, 0.11f, 0.15f),
            (783.99f, 0.11f, 0.16f),
            (880.00f, 0.13f, 0.17f),
            (1174.66f, 0.28f, 0.19f)
        }, 0.25f));
        public static AudioClip Defeat => Get("defeat", () => MakeToneSequence("Defeat", new[]
        {
            (440.00f, 0.14f, 0.15f),
            (392.00f, 0.14f, 0.15f),
            (329.63f, 0.15f, 0.15f),
            (293.66f, 0.28f, 0.17f)
        }, 0.22f));

        private static AudioClip Get(string key, Func<AudioClip> factory)
        {
            AudioClip clip;
            if (!Cache.TryGetValue(key, out clip) || clip == null)
            {
                clip = factory();
                Cache[key] = clip;
            }
            return clip;
        }

        private static AudioClip MakeToneSequence(string name, (float freq, float duration, float amp)[] notes, float harmonicWeight)
        {
            int totalSamples = 0;
            for (int i = 0; i < notes.Length; i++) totalSamples += Mathf.Max(1, Mathf.RoundToInt(notes[i].duration * SampleRate));
            var samples = new float[totalSamples];
            int cursor = 0;
            for (int n = 0; n < notes.Length; n++)
            {
                int len = Mathf.Max(1, Mathf.RoundToInt(notes[n].duration * SampleRate));
                float freq = notes[n].freq;
                float amp = notes[n].amp;
                for (int i = 0; i < len && cursor + i < totalSamples; i++)
                {
                    float t = i / (float)SampleRate;
                    float u = i / (float)len;
                    float env = Mathf.Min(1f, u / 0.06f) * Mathf.Pow(1f - u, 1.45f);
                    float wave = Mathf.Sin(2f * Mathf.PI * freq * t)
                        + harmonicWeight * Mathf.Sin(2f * Mathf.PI * freq * 2f * t);
                    samples[cursor + i] = Mathf.Clamp(wave * amp * env, -0.9f, 0.9f);
                }
                cursor += len;
            }
            var clip = AudioClip.Create("SFX_" + name, totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip MakeChord(string name, float duration, float[] freqs, float amp)
        {
            int len = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
            var samples = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SampleRate;
                float u = i / (float)len;
                float env = Mathf.Min(1f, u / 0.03f) * Mathf.Pow(1f - u, 1.8f);
                float sum = 0f;
                for (int f = 0; f < freqs.Length; f++)
                    sum += Mathf.Sin(2f * Mathf.PI * freqs[f] * t);
                samples[i] = Mathf.Clamp((sum / freqs.Length) * amp * env, -0.9f, 0.9f);
            }
            var clip = AudioClip.Create("SFX_" + name, len, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip MakeImpact(string name, float duration, float startFreq, float endFreq, float amp, float noiseMix)
        {
            int len = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
            var samples = new float[len];
            var rng = new System.Random(name.GetHashCode());
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float u = i / (float)len;
                float freq = Mathf.Lerp(startFreq, endFreq, u);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = Mathf.Min(1f, u / 0.02f) * Mathf.Pow(1f - u, 2.0f);
                float noise = ((float)rng.NextDouble() * 2f - 1f) * noiseMix * Mathf.Pow(1f - u, 3.0f);
                samples[i] = Mathf.Clamp((Mathf.Sin(phase) * amp + noise) * env, -0.9f, 0.9f);
            }
            var clip = AudioClip.Create("SFX_" + name, len, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }

    /// <summary>
    /// Observer Pattern extension: listens to BattleController.EventReceived and plays
    /// context-aware sound effects without coupling BattleService to Unity AudioSource.
    /// </summary>
    internal sealed class BattleAudioObserver : IDisposable
    {
        private readonly BattleController _controller;
        private readonly AudioSource _source;
        private readonly Func<bool> _isSoundEnabled;
        private readonly Func<float> _getVolume;
        private readonly Dictionary<string, float> _lastPlayedAt = new Dictionary<string, float>();
        private bool _disposed;

        public BattleAudioObserver(BattleController controller, AudioSource source, Func<bool> isSoundEnabled, Func<float> getVolume)
        {
            _controller = controller ?? throw new ArgumentNullException(nameof(controller));
            _source = source;
            _isSoundEnabled = isSoundEnabled ?? (() => true);
            _getVolume = getVolume ?? (() => 0.7f);
            _controller.EventReceived += OnBattleEvent;
        }

        private void OnBattleEvent(BattleEvent battleEvent)
        {
            if (battleEvent == null || _source == null || !_isSoundEnabled()) return;
            float volume = Mathf.Clamp01(_getVolume());
            if (volume <= 0.001f) return;

            AudioClip clip = ResolveClip(battleEvent);
            if (clip == null) return;

            float now = Time.unscaledTime;
            float prev;
            if (_lastPlayedAt.TryGetValue(battleEvent.Kind, out prev) && now - prev < 0.065f)
                return;
            _lastPlayedAt[battleEvent.Kind] = now;
            _source.PlayOneShot(clip, volume);
        }

        private static AudioClip ResolveClip(BattleEvent e)
        {
            switch (e.Kind)
            {
                case "buy": return GameSoundBank.Buy;
                case "shop-roll": return GameSoundBank.Roll;
                case "sell": return GameSoundBank.Buy;
                case "play": return GameSoundBank.PlayCard;
                case "attack":
                case "skill-damage":
                case "weapon": return GameSoundBank.Attack;
                case "shield": return GameSoundBank.ShieldBreak;
                case "heal":
                case "skill-heal": return GameSoundBank.Heal;
                case "trap":
                case "destroy_hidden": return GameSoundBank.Trap;
                case "equip": return GameSoundBank.Equip;
                case "death": return GameSoundBank.Death;
                case "boss": return GameSoundBank.Boss;
                case "result":
                    return e.PlayerId == 0 ? GameSoundBank.Victory : GameSoundBank.Defeat;
                default: return null;
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _controller.EventReceived -= OnBattleEvent;
        }
    }
}
