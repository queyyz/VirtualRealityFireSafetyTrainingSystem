using System.Globalization;
using UnityEngine;

namespace FireSafetyTraining
{
    /// <summary>Comfort settings of the trainee (FR-05.03, FR-05.04), kept on this device.</summary>
    public static class TrainingComfort
    {
        public static readonly float[] Speeds = { 1f, 1.5f, 2f };
        public static readonly int[] Turns = { 30, 45 };

        public static int SpeedIndex
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt("vrfs.speed", 1), 0, Speeds.Length - 1);
            set => Save("vrfs.speed", Mathf.Clamp(value, 0, Speeds.Length - 1));
        }

        public static int TurnIndex
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt("vrfs.turn", 0), 0, Turns.Length - 1);
            set => Save("vrfs.turn", Mathf.Clamp(value, 0, Turns.Length - 1));
        }

        public static bool Vignette
        {
            get => PlayerPrefs.GetInt("vrfs.vignette", 1) != 0;
            set => Save("vrfs.vignette", value ? 1 : 0);
        }

        /// <summary>0-100.</summary>
        public static int Volume
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt("vrfs.volume", 80), 0, 100);
            set
            {
                Save("vrfs.volume", Mathf.Clamp(value, 0, 100));
                ApplyVolume();
            }
        }

        public static float Speed => Speeds[SpeedIndex];
        public static int TurnDegrees => Turns[TurnIndex];

        /// <summary>Warnings and the alarm never go below half of full volume.</summary>
        public static float WarningVolume => Mathf.Max(0.5f, Volume / 100f);

        public static void ApplyVolume()
        {
            AudioListener.volume = Volume / 100f;
        }

        /// <summary>Text stored in the session record.</summary>
        public static string Summary()
        {
            return "speed=" + Speed.ToString("0.0", CultureInfo.InvariantCulture) + ";turn=" + TurnDegrees +
                   ";vignette=" + (Vignette ? "on" : "off") + ";volume=" + Volume;
        }

        private static void Save(string key, int value)
        {
            PlayerPrefs.SetInt(key, value);
            PlayerPrefs.Save();
        }
    }
}
