using System;
using System.Collections.Generic;

namespace VRFireSafety.Core
{
    /// <summary>Proposed default values from section 3.6 (6). To be tuned after the pilot and expert review.</summary>
    public sealed class FireModelSettings
    {
        public double StartLevel = 20;
        public double GrowthPerSecond = 1;
        public double CorrectSuppressionPerSecond = 8;
        public double OffBaseFactor = 0.5;
        public double SpreadJump = 15;
        /// <summary>Half-effect extinguishers (FR-02.13): share of the normal suppression.</summary>
        public double HalfEffectFactor = 0.5;
        /// <summary>Half-effect extinguishers never bring the fire below this level.</summary>
        public double HalfEffectFloor = 1;
        /// <summary>Seconds until the fire is back at its level from before the burst.</summary>
        public double ReigniteSeconds = 5;
        public double AgentSeconds = 10;
        public double EvacuateLevel = 60;
        public double EvacuateAfterSeconds = 60;
        public double MaxLevel = 100;
    }

    /// <summary>What one Tick did, so the game can log events and show feedback.</summary>
    public sealed class FireTickResult
    {
        public bool Sprayed;
        public SprayEffect Effect = SprayEffect.Ineffective;
        public bool SpreadApplied;
        public bool CriticalApplied;
        public bool Reignited;
        public bool JustExtinguished;
        public EvacuationReason NewWarning = EvacuationReason.None;
    }

    /// <summary>
    /// Fire level 0–100 model (section 3.6 (6)). Starts small, grows over time, drops when a
    /// suitable extinguisher is sprayed at the base, and raises an evacuation warning once
    /// when any of the four conditions is met.
    /// </summary>
    public sealed class FireModel
    {
        private readonly FireModelSettings settings;
        private readonly Dictionary<ExtinguisherType, double> agentLeft = new Dictionary<ExtinguisherType, double>();
        private bool hasExtinguisher;
        private ExtinguisherType current;
        private bool holdingDown;          // a half-effect extinguisher is keeping the flames down
        private double reigniteTarget;     // level before the burst
        private double reigniteLeft;       // seconds until the fire is back at reigniteTarget
        private double reigniteRate;       // level per second on top of the normal growth
        private bool spreadAppliedThisBurst;
        private bool sprayBlocked;
        private List<ExtinguisherType> usable; // suitable extinguishers in the scene, null = unknown

        public FireModel(FireClass fireClass, FireModelSettings settings)
        {
            if (settings == null) throw new ArgumentNullException("settings");
            this.settings = settings;
            FireClass = fireClass;
            Level = settings.StartLevel;
        }

        public FireClass FireClass { get; private set; }
        public double Level { get; private set; }
        public double Elapsed { get; private set; }
        public bool Extinguished { get; private set; }
        public bool CriticalErrorOccurred { get; private set; }
        public EvacuationReason Warning { get; private set; }
        public FireModelSettings Settings { get { return settings; } }

        public bool HasExtinguisher { get { return hasExtinguisher; } }
        public ExtinguisherType CurrentExtinguisher { get { return current; } }

        /// <summary>After a critical error spraying is stopped (section 3.6 (2)).</summary>
        public bool SprayBlocked { get { return sprayBlocked; } }

        public double AgentRemaining
        {
            get
            {
                if (!hasExtinguisher) return 0;
                double left;
                return agentLeft.TryGetValue(current, out left) ? left : settings.AgentSeconds;
            }
        }

        /// <summary>Switch to a confirmed extinguisher. Each extinguisher keeps its own remaining agent.</summary>
        public void EquipExtinguisher(ExtinguisherType type)
        {
            if (!agentLeft.ContainsKey(type)) agentLeft[type] = settings.AgentSeconds;
            current = type;
            hasExtinguisher = true;
        }

        /// <summary>
        /// Tell the model which extinguishers the scene has. The "agent empty" warning then waits until every
        /// suitable one is empty (FR-02.06), because the trainee may still take another (FR-02.11).
        /// </summary>
        public void SetAvailable(IEnumerable<ExtinguisherType> types)
        {
            usable = new List<ExtinguisherType>();
            foreach (ExtinguisherType t in types)
                if (ExtinguisherRules.IsSuitable(FireClass, t) && !usable.Contains(t)) usable.Add(t);
            if (usable.Count == 0) usable = null; // nothing here can put it out: judge the held extinguisher
        }

        private bool NoUsableAgentLeft()
        {
            if (usable == null) return hasExtinguisher && AgentRemaining <= 0;
            foreach (ExtinguisherType t in usable)
            {
                double left;
                if (!agentLeft.TryGetValue(t, out left) || left > 0) return false;
            }
            return true;
        }

        public void UnequipExtinguisher()
        {
            hasExtinguisher = false;
        }

        /// <summary>
        /// Advance the simulation. <paramref name="spraying"/> means agent is actually leaving the
        /// nozzle (pin pulled and lever squeezed). <paramref name="onFire"/> means the stream hits the
        /// fire, <paramref name="onBase"/> means it hits the base of the fire.
        /// </summary>
        public FireTickResult Tick(double dt, bool spraying, bool onFire, bool onBase)
        {
            var result = new FireTickResult();
            if (dt < 0) dt = 0;
            if (Extinguished) return result;

            Elapsed += dt;
            double before = Level;
            Level += settings.GrowthPerSecond * dt;

            bool canSpray = spraying && hasExtinguisher && !sprayBlocked && AgentRemaining > 0;
            bool halfEffectHit = false;
            double realDrop = 0; // taken off by a suitable extinguisher this tick
            if (canSpray)
            {
                result.Sprayed = true;
                double used = Math.Min(dt, AgentRemaining);
                agentLeft[current] = AgentRemaining - used;

                SprayEffect effect = ExtinguisherRules.GetEffect(FireClass, current);
                result.Effect = effect;
                if (onFire)
                {
                    double rate = settings.CorrectSuppressionPerSecond * (onBase ? 1.0 : settings.OffBaseFactor) * used;
                    switch (effect)
                    {
                        case SprayEffect.Effective:
                            Level -= rate;
                            realDrop = rate;
                            break;
                        case SprayEffect.Reignite:
                            if (!holdingDown)
                            {
                                // Short bursts must not wear the fire down: while it is still coming back, keep the older target.
                                reigniteTarget = reigniteLeft > 0 ? Math.Max(reigniteTarget, before) : before;
                                reigniteLeft = 0;
                                holdingDown = true;
                            }
                            halfEffectHit = true;
                            Level -= Math.Min(rate * settings.HalfEffectFactor, Math.Max(0, Level - settings.HalfEffectFloor));
                            break;
                        case SprayEffect.Spread:
                            if (!spreadAppliedThisBurst)
                            {
                                Level += settings.SpreadJump;
                                spreadAppliedThisBurst = true;
                                result.SpreadApplied = true;
                            }
                            break;
                        case SprayEffect.Critical:
                            if (FireClass == FireClass.K) Level += settings.SpreadJump;
                            CriticalErrorOccurred = true;
                            sprayBlocked = true;
                            result.CriticalApplied = true;
                            break;
                    }
                }
            }
            else
            {
                spreadAppliedThisBurst = false;
            }

            // A half-effect extinguisher only holds the flames down while it keeps hitting them: when the
            // spray stops, misses, runs out or the extinguisher changes, the fire comes back within ReigniteSeconds.
            if (holdingDown && !halfEffectHit) StartReignite(before, result);
            // What a suitable extinguisher takes off is gone for good, so the fire no longer returns to the full old level.
            if (reigniteLeft > 0) reigniteTarget -= realDrop;
            if (!halfEffectHit && reigniteLeft > 0)
            {
                double step = Math.Min(dt, reigniteLeft);
                Level += reigniteRate * step;
                reigniteLeft -= step;
                if (reigniteLeft < 1e-9)
                {
                    reigniteLeft = 0;
                    if (Math.Abs(Level - reigniteTarget) < 1e-6) Level = reigniteTarget; // rounding only
                }
            }
            if (halfEffectHit && AgentRemaining <= 0) StartReignite(Level, result);

            // Flames that are only held down are not out yet: the fire they come back to must be put out as well.
            const double nothing = 1e-6;
            if (reigniteLeft <= 0) keptAlight = false;
            if (keptAlight && reigniteTarget <= nothing)
            {
                Level = 0; // what is left was only shown because the fire was still coming back
            }
            else if (Level <= 0 && reigniteLeft > 0 && reigniteTarget > nothing)
            {
                keptAlight = true;
                Level = Math.Min(settings.HalfEffectFloor, reigniteTarget);
                reigniteRate = Math.Max(0, (reigniteTarget - Level) / reigniteLeft - settings.GrowthPerSecond);
            }
            if (Level > settings.MaxLevel) Level = settings.MaxLevel;
            if (Level <= 0)
            {
                Level = 0;
                Extinguished = true;
                result.JustExtinguished = true;
                return result;
            }

            if (Warning == EvacuationReason.None)
            {
                EvacuationReason reason = CheckEvacuation();
                if (reason != EvacuationReason.None)
                {
                    Warning = reason;
                    result.NewWarning = reason;
                }
            }
            return result;
        }

        /// <summary>The flames reached 0 while part of the fire was still coming back, so a small flame is shown.</summary>
        private bool keptAlight;

        private void StartReignite(double from, FireTickResult result)
        {
            holdingDown = false;
            if (reigniteTarget <= from) return;
            reigniteLeft = settings.ReigniteSeconds;
            reigniteRate = Math.Max(0, (reigniteTarget - from) / settings.ReigniteSeconds - settings.GrowthPerSecond);
            result.Reignited = true;
        }

        private EvacuationReason CheckEvacuation()
        {
            if (CriticalErrorOccurred) return EvacuationReason.CriticalError;
            if (Level >= settings.EvacuateLevel) return EvacuationReason.FireTooLarge;
            if (NoUsableAgentLeft()) return EvacuationReason.AgentEmpty;
            if (Elapsed > settings.EvacuateAfterSeconds) return EvacuationReason.TimeLimit;
            return EvacuationReason.None;
        }

        public static string ThaiReason(EvacuationReason reason)
        {
            switch (reason)
            {
                case EvacuationReason.FireTooLarge: return "ไฟลุกลามจนเกินกว่าถังดับเพลิงจะควบคุมได้";
                case EvacuationReason.AgentEmpty: return "สารในถังหมดแล้วแต่ไฟยังไม่ดับ";
                case EvacuationReason.CriticalError: return "เกิดข้อผิดพลาดวิกฤตจากการใช้ถังผิดชนิด";
                case EvacuationReason.TimeLimit: return "ใช้เวลาดับไฟนานเกิน 60 วินาทีแล้ว";
            }
            return "";
        }
    }
}
