namespace VRFireSafety.Core
{
    /// <summary>
    /// Fire class / extinguisher table from section 3.6 (1) and the per-stage racks and
    /// wrong-choice effects from section 3.6 (2). This is the DRAFT table that still
    /// needs the fire expert's review (RULE-03, RULE-10): keep RuleVersion in step with it.
    /// </summary>
    public static class ExtinguisherRules
    {
        public const string RuleVersion = "0.4-draft";

        /// <summary>Table (1): suitable extinguishers per fire class.</summary>
        public static bool IsSuitable(FireClass fire, ExtinguisherType type)
        {
            switch (fire)
            {
                case FireClass.A:
                    return type == ExtinguisherType.Water || type == ExtinguisherType.Foam || type == ExtinguisherType.DryChemicalABC;
                case FireClass.B:
                    return type == ExtinguisherType.Foam || type == ExtinguisherType.DryChemicalABC || type == ExtinguisherType.CO2;
                case FireClass.C:
                    return type == ExtinguisherType.CO2 || type == ExtinguisherType.DryChemicalABC || type == ExtinguisherType.CleanAgent;
                case FireClass.K:
                    return type == ExtinguisherType.WetChemical;
            }
            return false;
        }

        /// <summary>Table (2): what happens in the game when this extinguisher is sprayed on this fire.</summary>
        public static SprayEffect GetEffect(FireClass fire, ExtinguisherType type)
        {
            if (IsSuitable(fire, type)) return SprayEffect.Effective;
            switch (fire)
            {
                case FireClass.A:
                    return (type == ExtinguisherType.CO2 || type == ExtinguisherType.CleanAgent) ? SprayEffect.Reignite : SprayEffect.Ineffective;
                case FireClass.B:
                    return type == ExtinguisherType.Water ? SprayEffect.Spread : SprayEffect.Ineffective;
                case FireClass.C:
                    return (type == ExtinguisherType.Water || type == ExtinguisherType.Foam) ? SprayEffect.Critical : SprayEffect.Ineffective;
                case FireClass.K:
                    return type == ExtinguisherType.Water ? SprayEffect.Critical : SprayEffect.Reignite; // wet chemical returned above
            }
            return SprayEffect.Ineffective;
        }

        /// <summary>Table (2): the four extinguishers on the rack of each fire stage.</summary>
        public static ExtinguisherType[] RackFor(FireClass fire)
        {
            if (fire == FireClass.K)
            {
                return new[] { ExtinguisherType.Water, ExtinguisherType.DryChemicalABC, ExtinguisherType.CO2, ExtinguisherType.WetChemical };
            }
            return new[] { ExtinguisherType.Water, ExtinguisherType.Foam, ExtinguisherType.DryChemicalABC, ExtinguisherType.CO2 };
        }

        public static readonly ExtinguisherType[] AllTypes =
        {
            ExtinguisherType.Water, ExtinguisherType.Foam, ExtinguisherType.DryChemicalABC,
            ExtinguisherType.CO2, ExtinguisherType.CleanAgent, ExtinguisherType.WetChemical
        };

        public static readonly FireClass[] AllClasses = { FireClass.A, FireClass.B, FireClass.C, FireClass.K };

        /// <summary>The extinguisher as it is logged.</summary>
        public static string Code(ExtinguisherType type)
        {
            switch (type)
            {
                case ExtinguisherType.Water: return "water";
                case ExtinguisherType.Foam: return "foam";
                case ExtinguisherType.DryChemicalABC: return "abc";
                case ExtinguisherType.CO2: return "co2";
                case ExtinguisherType.CleanAgent: return "clean_agent";
                case ExtinguisherType.WetChemical: return "wet_chemical";
            }
            return type.ToString();
        }

        public static string ThaiName(ExtinguisherType type)
        {
            switch (type)
            {
                case ExtinguisherType.Water: return "ถังน้ำ";
                case ExtinguisherType.Foam: return "ถังโฟม";
                case ExtinguisherType.DryChemicalABC: return "ถังผงเคมีแห้ง ABC";
                case ExtinguisherType.CO2: return "ถังคาร์บอนไดออกไซด์ (CO2)";
                case ExtinguisherType.CleanAgent: return "ถังสารสะอาด";
                case ExtinguisherType.WetChemical: return "ถังสารเคมีเปียก";
            }
            return type.ToString();
        }

        /// <summary>Short label printed on the 3D model (ASCII so any font can draw it).</summary>
        public static string ShortLabel(ExtinguisherType type)
        {
            switch (type)
            {
                case ExtinguisherType.Water: return "WATER";
                case ExtinguisherType.Foam: return "FOAM";
                case ExtinguisherType.DryChemicalABC: return "ABC";
                case ExtinguisherType.CO2: return "CO2";
                case ExtinguisherType.CleanAgent: return "CLEAN";
                case ExtinguisherType.WetChemical: return "WET CHEM";
            }
            return type.ToString();
        }

        public static string ThaiName(FireClass fire)
        {
            switch (fire)
            {
                case FireClass.A: return "ประเภท A เชื้อเพลิงของแข็งทั่วไป";
                case FireClass.B: return "ประเภท B ของเหลวไวไฟ";
                case FireClass.C: return "ประเภท C อุปกรณ์ไฟฟ้าที่ยังมีกระแส";
                case FireClass.K: return "ประเภท K น้ำมันปรุงอาหาร";
            }
            return fire.ToString();
        }

        public static string Examples(FireClass fire)
        {
            switch (fire)
            {
                case FireClass.A: return "ไม้ กระดาษ ผ้า";
                case FireClass.B: return "เบนซิน ทินเนอร์";
                case FireClass.C: return "ปลั๊กพ่วง เครื่องใช้ไฟฟ้า";
                case FireClass.K: return "น้ำมันทอดในกระทะ";
            }
            return "";
        }

        public static string SuitableText(FireClass fire)
        {
            switch (fire)
            {
                case FireClass.A: return "น้ำ, โฟม, ผงเคมีแห้ง ABC";
                case FireClass.B: return "โฟม, ผงเคมีแห้ง ABC, CO2";
                case FireClass.C: return "CO2, ผงเคมีแห้ง ABC, สารสะอาด";
                case FireClass.K: return "ถังสารเคมีเปียก";
            }
            return "";
        }

        public static string ForbiddenText(FireClass fire)
        {
            switch (fire)
            {
                case FireClass.A: return "CO2, สารสะอาด (ไม่เหมาะ ไฟอาจกลับมาลุกใหม่)";
                case FireClass.B: return "น้ำ (ทำให้ไฟกระจาย)";
                case FireClass.C: return "น้ำ, โฟม (นำไฟฟ้า)";
                case FireClass.K: return "น้ำ (น้ำมันกระเด็นและไฟลุกมากขึ้น)";
            }
            return "";
        }

        /// <summary>Feedback shown when the trainee confirms an unsuitable extinguisher.</summary>
        public static string WrongChoiceExplanation(FireClass fire, ExtinguisherType type)
        {
            switch (GetEffect(fire, type))
            {
                case SprayEffect.Reignite:
                    return ThaiName(type) + " ไม่เหมาะกับ" + ThaiName(fire) + ": ไฟยุบลงแล้วกลับมาลุกใหม่หลังหยุดฉีด";
                case SprayEffect.Spread:
                    return ThaiName(type) + " ทำให้ไฟของเหลวไวไฟกระจายตัวและลุกมากขึ้น";
                case SprayEffect.Critical:
                    if (fire == FireClass.C) return "ข้อผิดพลาดวิกฤต: " + ThaiName(type) + " นำไฟฟ้า ผู้ใช้อาจได้รับอันตรายจากไฟฟ้า";
                    return "ข้อผิดพลาดวิกฤต: น้ำทำให้น้ำมันร้อนกระเด็นและไฟลุกมากขึ้น";
                case SprayEffect.Ineffective:
                    return ThaiName(type) + " ไม่เหมาะกับ" + ThaiName(fire) + " ไฟยังไม่ดับ";
            }
            return "";
        }

        /// <summary>Which fire classes an extinguisher type suits, for the lesson panel.</summary>
        public static string SuitsClassesText(ExtinguisherType type)
        {
            var parts = new System.Collections.Generic.List<string>();
            foreach (var c in AllClasses)
            {
                if (IsSuitable(c, type)) parts.Add(c.ToString());
            }
            return parts.Count == 0 ? "-" : string.Join(", ", parts.ToArray());
        }
    }
}
