using E3Core.Classes;
using E3Core.Data;
using E3Core.Settings;
using E3Core.Utility;
using MonoCore;
using System;
using System.Collections.Generic;
using System.Dynamic;
using System.Linq;

namespace E3Core.Processors
{
    public static class Nukes
    {
        public static Logging _log = E3.Log;
        private static IMQ MQ = E3.MQ;
        private static ISpawns _spawns = E3.Spawns;
        private static Double _nukeDelayTimeStamp;
        private static Double _stunDelayTimeStamp;
        private static Double _pbaeDelayTimeStamp;

		[ExposedData("Nukes", "PBAEEnabled")]
		public static bool PBAEEnabled = false;

        public static void Reset()
        {
            PBAEEnabled = false;
        }

        [SubSystemInit]
        public static void Nukes_Init()
        {
            RegisterEvents();
        }
        private static void RegisterEvents()
        {

            EventProcessor.RegisterCommand("/pbaeon", (x) =>
            {
                 if (E3.CharacterSettings.PBAE.Count > 0)
                {
                    PBAEEnabled = true;
                    E3.Bots.Broadcast("Enabling PBAE");
                   
                }
                if (x.args.Count == 0)
                {
                   E3.Bots.BroadcastCommandToGroup($"/pbaeon all",x);
                }

            });

            EventProcessor.RegisterCommand("/pbaeoff", (x) =>
            {
                if (E3.CharacterSettings.PBAE.Count > 0)
                {
                    PBAEEnabled = false;
                    E3.Bots.Broadcast("Disabling PBAE");
                   
                }
                if (x.args.Count == 0)
                {
                    E3.Bots.BroadcastCommandToGroup($"/pbaeoff all");
                }
            });
        }


		[AdvSettingInvoke]
		public static void Check_AE()
        {
            if (PBAEEnabled  && E3.CharacterSettings.PBAE.Count>0&& MQ.Query<bool>($"!${{Bool[${{SpawnCount[npc radius {E3.GeneralSettings.Assists_AEThreatRange}]}}]}}"))
            {
                E3.Bots.Broadcast($"\aoDisabling PBAE as no more mobs in {E3.GeneralSettings.Assists_AEThreatRange} radius");
                PBAEEnabled = false;
            }
            if (PBAEEnabled)
            {
                Cast_PBAE(E3.CharacterSettings.PBAE, ref _pbaeDelayTimeStamp);
            }
        }

        [AdvSettingInvoke]
        public static void Check_Stuns()
        {

            Cast_Instant(E3.CharacterSettings.Stuns, ref _stunDelayTimeStamp);
        }
        [AdvSettingInvoke]
        public static void Check_Nukes()
        {

            Cast_Instant(E3.CharacterSettings.Nukes, ref _nukeDelayTimeStamp, chainInstants: true);
        }

        /// <summary>
        /// An AA or item that can be used during a spell's recovery time, and chained with others.
        /// </summary>
        private static bool IsInstant(Data.Spell spell)
        {
            //IgnoreReadyCheck entries always read as ready, so leave those to the main loop
            return (spell.CastType == CastingType.AA || spell.CastType == CastingType.Item) && spell.MyCastTime <= 500 && !spell.IgnoreReadyCheck;
        }

        /// <summary>
        /// When the server should be able to take another cast after this one. It refuses casts while one is in progress,
        /// and for a tick after any cast finishes, even one with no cast time.
        /// </summary>
        private static Int64 NextCastTime(Data.Spell previous)
        {
            if (previous == null) return 0;
            return previous.LastCastTimeStamp + (previous.MyCastTime > 0 ? (Int64)previous.MyCastTime + 100 : 50);
        }

        /// <summary>
        /// Is there something more important to do than the rest of the chain? The heal checks are the ones used while casting.
        /// </summary>
        private static bool ShouldStopChain(Int32 targetID)
        {
            if (Assist.AssistTargetID != targetID) return true;
            //Casting.Cast only checks for a corpse on detrimental targeted casts, so a self/PB AE instant would still go off.
            //the main loop's assist check turns the assist off.
            if (MQ.Query<bool>($"${{Spawn[id {targetID}].Type.Equal[Corpse]}}")) return true;
            if (NowCast.IsNowCastInQueue() || EventProcessor.CommandListQueueHasCommand("/backoff")) return true;

            Int32 currentMana = MQ.Query<Int32>("${Me.CurrentMana}");
            Int32 pctMana = MQ.Query<Int32>("${Me.PctMana}");
            return Heals.SomeoneNeedEmergencyHealing(currentMana, pctMana)
                || Heals.SomeoneNeedEmergencyHealingGroup(currentMana, pctMana)
                || Heals.SomeoneNeedsHealing(null, currentMana, pctMana); //priests only, false for everyone else
        }

        /// <summary>
        /// Casts the first ready entry in the list, then optionally chains the ready instant AAs/items.
        /// </summary>
        /// <param name="chainInstants">after a spell, use the ready instants from the list during its recovery time</param>
        /// <param name="instantsUntil">set on the chain's own pass: only use instants, and only those done by this time</param>
        /// <param name="previousCast">set on the chain's own pass: a short cast that may still be in progress</param>
        private static void Cast_Instant(List<Data.Spell> spells, ref Double delayTimeStamp, bool chainInstants = false, Int64 instantsUntil = 0, Data.Spell previousCast = null)
        {
            bool instantsOnly = instantsUntil > 0;
            if (Assist.AssistTargetID > 0)
            {
                //person in manual control and they are not on the assist target, chill.
                Int32 targetId = MQ.Query<Int32>("${Target.ID}");
                if(targetId!=Assist.AssistTargetID && e3util.IsManualControl())
                {
                    return;
                }
                //we should be assisting, check_AssistStatus, verifies its not a corpse.
                using (_log.Trace())
                {
                    Spawn s;
                    Int32 assistTargetID = Assist.AssistTargetID;
                    if (_spawns.TryByID(assistTargetID, out s))
                    {
                        bool giftOfManaSet = false;
                        bool giftOfMana = false;

                        foreach (var spell in spells)
                        {
							if (!spell.Enabled) continue;
							if (instantsOnly)
							{
								if (!IsInstant(spell)) continue;
								//spawn objects are pooled, so after a cast get it again. No longer there or a new target, the chain is over.
								if (Assist.AssistTargetID != assistTargetID || !_spawns.TryByID(assistTargetID, out s)) return;
							}
							//check Ifs on the spell
							if (!String.IsNullOrWhiteSpace(spell.Ifs))
                            {
                                if (!Casting.Ifs(spell))
                                {
                                    //failed check, onto the next
                                    continue;
                                }
                            }
                            //allow for other buff checks
                            bool haveDebuff = false;
                            Int32 haveDebuffCount = 0;
							if (spell.CheckForCollection.Count > 0)
							{
								foreach (var spellName in spell.CheckForCollection.Keys)
								{
									haveDebuff = MQ.Query<bool>($"${{Bool[${{Target.Buff[{spellName}]}}]}}");

                                    if (haveDebuff) haveDebuffCount++;

								}
                                if (haveDebuffCount!=spell.CheckForCollection.Count) continue;

							}

							//if there are resist settings setup for this spawn.
							if (E3.ResistSettings!=null && E3.ResistSettings.ShouldSkip(spell, s)) continue;

							//can't cast if it isn't ready
							//in a chain the previous instant may still be casting, that is waited on below
							if (Casting.InRange(Assist.AssistTargetID, spell) && Casting.CheckMana(spell) && Casting.CheckReady(spell, instantsOnly))
                            {
                                //we should have a valid target via check_assistStatus
                                if (spell.Delay > 0 && delayTimeStamp > 0 && Core.StopWatch.ElapsedMilliseconds < delayTimeStamp)
                                {
                                    //delay has been specified, skip this spell
                                    continue;

                                }
                                //reset delay timestamp
                                if (spell.Delay > 0)
                                {
                                    delayTimeStamp = 0;
                                }


                                if (spell.GiftOfMana)
                                {
                                    //can only cast if we have gift of mana. do we have it?
                                    if (!(giftOfManaSet))
                                    {
                                        giftOfMana = (MQ.Query<bool>("${Me.Song[Gift of Mana].ID}") || MQ.Query<bool>("${Me.Song[Celestial Gift].ID}") || MQ.Query<bool>("${Me.Song[Celestial Boon].ID}"));
                                        giftOfManaSet = true;
                                    }
                                    if (!giftOfMana)
                                    {
                                        continue;
                                    }

                                }
                                //aggro checks
                                if (spell.NoAggro)
                                {
                                    if (MQ.Query<bool>("${Me.TargetOfTarget.CleanName.Equal[${Me.CleanName}]}"))
                                    {
                                        continue;
                                    }
                                }
                                if (spell.PctAggro > 0 || spell.MinAggro > 0 || spell.MaxAggro > 0)
                                {
                                    Int32 pctAggro = MQ.Query<Int32>("${Me.PctAggro}");
                                    if (spell.PctAggro > 0 && pctAggro > spell.PctAggro)
                                    {
                                        continue;
                                    }
                                    if (spell.MinAggro > 0 && pctAggro < spell.MinAggro)
                                    {
                                        continue;
                                    }
                                    if (spell.MaxAggro > 0 && pctAggro >= spell.MaxAggro)
                                    {
                                        continue;
                                    }
                                }
                                //end aggro checks

                                //check for buff
                                if (!String.IsNullOrWhiteSpace(spell.CastIF))
                                {
                                    if (!MQ.Query<bool>($"${{Bool[${{Target.Buff[{spell.CastIF}]}}]}}"))
                                    {
                                        //doesn't have the buff we want
                                        continue;
                                    }
                                }

                                if (s.Distance < spell.MyRange)
                                {

                                    if (instantsOnly)
                                    {
                                        Int64 now = Core.StopWatch.ElapsedMilliseconds;
                                        Int64 startTime = Math.Max(now, NextCastTime(previousCast));
                                        //would run past the window, a shorter one further down may still fit
                                        if (startTime + (Int64)spell.MyCastTime > instantsUntil) continue;

                                        if (startTime > now) MQ.Delay((Int32)(startTime - now));
                                        if (Casting.IsCasting()) MQ.Delay(300, Casting.IsNotCasting);

                                        if (ShouldStopChain(assistTargetID)) return;
                                    }

                                    CastReturn result = Casting.Cast(Assist.AssistTargetID, spell);
                                    if (result == CastReturn.CAST_INTERRUPTFORHEAL)
                                    {
                                        return;
                                    }
                                    if (result == CastReturn.CAST_SUCCESS)
                                    {
                                        //if the spell is a delay time, lets make sure all other delay types are blocked for the
                                        //delay time
                                        if (spell.Delay > 0)
                                        {
                                            delayTimeStamp = Core.StopWatch.ElapsedMilliseconds + (spell.Delay * 1000);
                                        }
                                        if (instantsOnly)
                                        {
                                            //each entry gets one try per chain, so just carry on down the list
                                            previousCast = spell;
                                            continue;
                                        }
                                        //AAs and items are not held by the spell's recovery time, so fill it with the ready ones instead of one per main loop.
                                        //no recovery time, nothing to fill: the next spell can go right away.
                                        if (chainInstants && E3.CurrentClass != Class.Bard && spell.CastType == CastingType.Spell && spell.RecoveryTime > 0)
                                        {
                                            Cast_Instant(spells, ref delayTimeStamp, false, Core.StopWatch.ElapsedMilliseconds + (Int64)spell.RecoveryTime, spell.MyCastTime <= 500 ? spell : null);
                                        }
                                        return;
                                    }

                                }

                            }
                        }
                    }
                }
            }
        }
        private static void Cast_PBAE(List<Data.Spell> spells, ref Double delayTimeStamp)
        {

            //we should be assisting, check_AssistStatus, verifies its not a corpse.
            using (_log.Trace())
            {

                bool giftOfManaSet = false;
                bool giftOfMana = false;

                foreach (var spell in spells)
                {
					if (!spell.Enabled) continue;
					//check Ifs on the spell
					if (!String.IsNullOrWhiteSpace(spell.Ifs))
                    {
                        if (!Casting.Ifs(spell))
                        {
                            //failed check, onto the next
                            continue;
                        }
                    }
                    //can't cast if it isn't ready
                    if (Casting.CheckMana(spell) && Casting.CheckReady(spell))
                    {
                        //we should have a valid target via check_assistStatus
                        if (spell.Delay > 0 && delayTimeStamp > 0 && Core.StopWatch.ElapsedMilliseconds < delayTimeStamp)
                        {
                            //delay has been specified, skip this spell
                            continue;

                        }
                        //reset delay timestamp
                        if (spell.Delay > 0)
                        {
                            delayTimeStamp = 0;
                        }


                        if (spell.GiftOfMana)
                        {
                            //can only cast if we have gift of mana. do we have it?
                            if (!(giftOfManaSet))
                            {
                                giftOfMana = (MQ.Query<bool>("${Me.Song[Gift of Mana].ID}") || MQ.Query<bool>("${Me.Song[Celestial Gift].ID}") || MQ.Query<bool>("${Me.Song[Celestial Boon].ID}"));
                                giftOfManaSet = true;
                            }
                            if (!giftOfMana)
                            {
                                continue;
                            }

                        }
                
                    
                        CastReturn result = Casting.Cast(0, spell);
                        if (result == CastReturn.CAST_INTERRUPTFORHEAL)
                        {
                            return;
                        }
                        if (result == CastReturn.CAST_SUCCESS)
                        {
                            //if the spell is a delay time, lets make sure all other delay types are blocked for the
                            //delay time
                            if (spell.Delay > 0)
                            {
                                delayTimeStamp = Core.StopWatch.ElapsedMilliseconds + (spell.Delay * 1000);
                            }
                            return;
                        }
                    }
                }
            }
        }
    }
}
