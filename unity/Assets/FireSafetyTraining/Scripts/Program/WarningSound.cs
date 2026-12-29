using System.Collections.Generic;
using UnityEngine;
using RuleCore = VRFireSafety.Core;

namespace FireSafetyTraining
{
    /// <summary>
    /// Plays the sound that belongs to a warning (UI-01), never quieter than half volume (FR-05.04). A recorded voice in
    /// Resources/FireSafetyTraining/Warnings/&lt;warning code&gt; is used when there is one; otherwise the generated tone.
    /// </summary>
    public sealed class WarningSound : MonoBehaviour
    {
        private const int Rate = 22050;
        private static readonly Dictionary<RuleCore.WarningTone, AudioClip> tones = new Dictionary<RuleCore.WarningTone, AudioClip>();
        private static WarningSound instance;

        private AudioSource source;

        public static bool IsPlaying => instance != null && instance.source.isPlaying;

        /// <summary>The latest warning replaces one that still sounds, as its text does.</summary>
        public static void Play(string code)
        {
            RuleCore.WarningEntry warning = RuleCore.WarningCatalog.Find(code);
            if (warning == null)
            {
                Debug.LogError("Warning without a sound: " + code);
                return;
            }
            if (instance == null)
            {
                instance = new GameObject("WarningSound").AddComponent<WarningSound>();
                DontDestroyOnLoad(instance.gameObject); // the evacuation scene may load before the sound ends
                instance.source = instance.gameObject.AddComponent<AudioSource>();
                instance.source.playOnAwake = false;
                instance.source.ignoreListenerVolume = true;
                instance.source.priority = 0; // never dropped when many sounds play
            }
            AudioClip voice = Resources.Load<AudioClip>("FireSafetyTraining/Warnings/" + code);
            instance.source.clip = voice != null ? voice : Tone(warning.Tone);
            instance.source.volume = TrainingComfort.WarningVolume;
            instance.source.Play();
        }

        private static AudioClip Tone(RuleCore.WarningTone tone)
        {
            if (tones.TryGetValue(tone, out AudioClip clip) && clip != null) return clip;
            float[] samples = RuleCore.WarningCatalog.Samples(tone, Rate);
            clip = AudioClip.Create("Warning" + tone, samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            tones[tone] = clip;
            return clip;
        }
    }
}
