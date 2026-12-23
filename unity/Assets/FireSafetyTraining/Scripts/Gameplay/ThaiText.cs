using System.Text;
using UnityEngine.UI;

namespace FireSafetyTraining
{
    /// <summary>
    /// UI text that stacks Thai marks properly. Unity's text puts every tone mark at one height, so in words like
    /// "เริ่ม" it lands on top of the vowel. Sarabun-ThaiUI.ttf holds raised and shifted marks at U+F700 and up;
    /// this picks the right one from the letters around it.
    /// </summary>
    public sealed class ThaiText : Text
    {
        private const string Tones = "\u0E48\u0E49\u0E4A\u0E4B\u0E4C";
        private const string UpperVowels = "\u0E31\u0E34\u0E35\u0E36\u0E37\u0E47\u0E4D";
        private const string LowerVowels = "\u0E3A\u0E38\u0E39";
        private const char RaisedTone = '\uF700', LeftTone = '\uF705', LeftVowel = '\uF70A', LoweredVowel = '\uF711', ShortYoYing = '\uF714', ShortThoThan = '\uF715';

        public override string text
        {
            get => base.text;
            set
            {
                if (value == given) return; // the same line is often set every frame
                given = value;
                base.text = TrainingUiKit.HasThaiMarks ? Shape(value) : value;
            }
        }

        private string given;

        public static string Shape(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            StringBuilder shaped = null;
            char letter = '\0'; // the consonant the marks belong to
            int letterAt = 0;
            bool vowelAbove = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i], use = c;
                int tone = Tones.IndexOf(c), upper = UpperVowels.IndexOf(c), lower = LowerVowels.IndexOf(c);
                bool tall = letter == 'ป' || letter == 'ฝ' || letter == 'ฟ';
                if (tone >= 0)
                {
                    bool beforeSaraAm = i + 1 < s.Length && s[i + 1] == '\u0E33';
                    if (vowelAbove || beforeSaraAm) use = (char)(RaisedTone + tone);
                    else if (tall) use = (char)(LeftTone + tone);
                }
                else if (upper >= 0)
                {
                    vowelAbove = true;
                    if (tall) use = (char)(LeftVowel + upper);
                }
                else if (lower >= 0)
                {
                    if (letter == 'ฎ' || letter == 'ฏ') use = (char)(LoweredVowel + lower);
                    else if (letter == 'ญ' || letter == 'ฐ')
                    {
                        shaped = shaped ?? new StringBuilder(s);
                        shaped[letterAt] = letter == 'ญ' ? ShortYoYing : ShortThoThan;
                    }
                }
                else if (c < LeftVowel - 10 || c > ShortThoThan) // marks shaped before keep their letter
                {
                    letter = c;
                    letterAt = i;
                    vowelAbove = false;
                }
                if (use == c) continue;
                shaped = shaped ?? new StringBuilder(s);
                shaped[i] = use;
            }
            return shaped == null ? s : shaped.ToString();
        }
    }
}
