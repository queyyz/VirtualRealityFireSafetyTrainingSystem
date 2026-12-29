using System;
using System.Collections.Generic;

namespace VRFireSafety.Core
{
    /// <summary>What a warning asks for. Each one has its own sound.</summary>
    public enum WarningTone { Caution, TurnBack, Evacuate }

    public sealed class WarningEntry
    {
        public readonly string Code;
        public readonly string Text;
        public readonly WarningTone Tone;

        public WarningEntry(string code, WarningTone tone, string text)
        {
            Code = code;
            Tone = tone;
            Text = text;
        }
    }

    /// <summary>
    /// Every warning of the training with its Thai text and its sound, so none can be shown without a sound
    /// (UI-01, NFR-09). The codes are the ones in the event log where the warning is logged.
    /// </summary>
    public static class WarningCatalog
    {
        // Fire stages: the system advises to evacuate (FR-02.06)
        public const string FireTooLarge = "level_60";
        public const string AgentEmpty = "agent_empty";
        public const string CriticalError = "critical_error";
        public const string TimeLimit = "over_60_seconds";
        // Fire stages: mistakes. The screen shows a longer explanation of what was wrong.
        public const string WrongExtinguisher = "wrong_extinguisher";
        public const string PassOutOfOrder = "pass_out_of_order";
        public const string StillClassC = "breaker_off_still_class_c";
        // Evacuation stages
        public const string BlockedRoute = "blocked_route";
        public const string ReturnedToRoom = "returned_to_room";
        public const string EnteredElevator = "entered_elevator";
        public const string ElevatorNotWorking = "elevator_not_working";
        public const string WentUpstairs = "went_upstairs";
        public const string EnteredRestroom = "entered_restroom";
        public const string StandingInSmoke = "standing_in_smoke";

        private static readonly WarningEntry[] entries =
        {
            new WarningEntry(FireTooLarge, WarningTone.Evacuate, "ไฟลุกลามจนเกินกว่าถังดับเพลิงจะควบคุมได้"),
            new WarningEntry(AgentEmpty, WarningTone.Evacuate, "สารในถังหมดแล้วแต่ไฟยังไม่ดับ"),
            new WarningEntry(CriticalError, WarningTone.Evacuate, "เกิดข้อผิดพลาดวิกฤตจากการใช้ถังผิดชนิด"),
            new WarningEntry(TimeLimit, WarningTone.Evacuate, "ใช้เวลาดับไฟนานเกิน 60 วินาทีแล้ว"),
            new WarningEntry(WrongExtinguisher, WarningTone.Caution, "ถังนี้ไม่เหมาะกับไฟประเภทนี้"),
            new WarningEntry(PassOutOfOrder, WarningTone.Caution, "ทำขั้นตอน PASS ผิดลำดับ"),
            new WarningEntry(StillClassC, WarningTone.Caution, "ตัดไฟแล้ว แต่ยังให้ถือว่าเป็นไฟประเภท C ห้ามใช้น้ำหรือโฟม"),
            new WarningEntry(BlockedRoute, WarningTone.TurnBack, "ข้างหน้ามีไฟ ห้ามเข้าใกล้ ให้ถอยออกแล้วไปทางบันไดหนีไฟ"),
            new WarningEntry(ReturnedToRoom, WarningTone.TurnBack, "ออกจากห้องแล้วห้ามย้อนกลับเข้าไป"),
            new WarningEntry(EnteredElevator, WarningTone.TurnBack, "ห้ามใช้ลิฟต์เมื่อเกิดเพลิงไหม้ ให้ใช้บันไดหนีไฟ"),
            new WarningEntry(ElevatorNotWorking, WarningTone.TurnBack, "ลิฟต์ใช้งานไม่ได้เมื่อเกิดเพลิงไหม้ ให้ใช้บันไดหนีไฟ"),
            new WarningEntry(WentUpstairs, WarningTone.TurnBack, "ห้ามหนีขึ้นชั้นบน ให้ลงไปทางออก"),
            new WarningEntry(EnteredRestroom, WarningTone.TurnBack, "ห้ามหลบในห้องน้ำ เพราะไม่มีทางออก"),
            new WarningEntry(StandingInSmoke, WarningTone.Caution, "มีควัน ให้ก้มต่ำ"),
        };

        public static IList<WarningEntry> All { get { return entries; } }

        /// <summary>The warning with this code, or null.</summary>
        public static WarningEntry Find(string code)
        {
            foreach (WarningEntry e in entries)
                if (e.Code == code) return e;
            return null;
        }

        /// <summary>The Thai text, or an empty string for an unknown code.</summary>
        public static string Text(string code)
        {
            WarningEntry e = Find(code);
            return e == null ? "" : e.Text;
        }

        /// <summary>The sound itself, one channel, -1 to 1. Pitch and rhythm differ from the alarm bell and from each other.</summary>
        public static float[] Samples(WarningTone tone, int rate)
        {
            switch (tone)
            {
                case WarningTone.TurnBack: return Beeps(rate, 0.12, 0.07, 1400, 1400, 1400);
                case WarningTone.Evacuate: return Beeps(rate, 0.22, 0.04, 700, 1000, 1400, 700, 1000, 1400);
                default: return Beeps(rate, 0.18, 0.08, 1100, 850);
            }
        }

        private static float[] Beeps(int rate, double seconds, double gap, params double[] hertz)
        {
            int beep = (int)(seconds * rate), step = beep + (int)(gap * rate);
            var samples = new float[step * hertz.Length];
            for (int n = 0; n < hertz.Length; n++)
            {
                for (int i = 0; i < beep; i++)
                {
                    double t = i / (double)rate;
                    double edge = Math.Min(1, Math.Min(i, beep - 1 - i) / (0.008 * rate)); // no clicks
                    double wave = 0.75 * Math.Sin(2 * Math.PI * hertz[n] * t) + 0.25 * Math.Sin(6 * Math.PI * hertz[n] * t);
                    samples[n * step + i] = (float)(0.8 * edge * wave);
                }
            }
            return samples;
        }
    }
}
