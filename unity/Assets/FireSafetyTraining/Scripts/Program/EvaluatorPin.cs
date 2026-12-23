using System;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace FireSafetyTraining
{
    /// <summary>
    /// The evaluator's 6-digit PIN (FR-06.07). There is no built-in PIN: the evaluator sets one the first time.
    /// Only a salted hash is kept. It keeps trainees out of the menu; it is not protection against someone who
    /// has the device's files.
    /// </summary>
    public static class EvaluatorPin
    {
        private const string HashKey = "vrfs.pin.hash";
        private const string SaltKey = "vrfs.pin.salt";
        private const int Rounds = 20000;

        public static bool IsSet => PlayerPrefs.HasKey(HashKey) && PlayerPrefs.HasKey(SaltKey);

        public static bool IsValid(string pin)
        {
            if (pin == null || pin.Length != 6) return false;
            foreach (char c in pin) if (c < '0' || c > '9') return false;
            return true;
        }

        public static void Set(string pin)
        {
            if (!IsValid(pin)) throw new ArgumentException("PIN must have 6 digits");
            var salt = new byte[16];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(salt);
            PlayerPrefs.SetString(SaltKey, Convert.ToBase64String(salt));
            PlayerPrefs.SetString(HashKey, Hash(pin, salt));
            PlayerPrefs.Save();
        }

        public static bool Check(string pin)
        {
            if (!IsSet || !IsValid(pin)) return false;
            byte[] salt = Convert.FromBase64String(PlayerPrefs.GetString(SaltKey));
            return Hash(pin, salt) == PlayerPrefs.GetString(HashKey);
        }

        private static string Hash(string pin, byte[] salt)
        {
            using (var derive = new Rfc2898DeriveBytes(Encoding.ASCII.GetBytes(pin), salt, Rounds, HashAlgorithmName.SHA256))
                return Convert.ToBase64String(derive.GetBytes(32));
        }
    }
}
