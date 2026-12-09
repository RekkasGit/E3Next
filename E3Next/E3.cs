using E3Core.Classes;
using E3Core.Server;
using E3Core.Settings;
using E3Core.Settings.FeatureSettings;
using E3Core.Utility;
using MonoCore;
using NetMQ;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;

namespace E3Core.Processors
{
    /// <summary>
    /// The main file from which all other processing is called.
    /// </summary>
    public static class E3
	{
		public static bool _amIDead = false;
		/// <summary>
		/// The main processing loop. Things are broken up to keep this loop small and understandable.
		/// </summary>
		public static void Process()
		{
		
			_amIDead = Basics.AmIDead();
			if (!ShouldRun())
			{
				return;
			}
			//Init is here to make sure we only Init while InGame, as some queries will fail if not in game
			if (!IsInit) { Init(); }
			
			//auto X min gc check
			CheckGC();

			
			//did someone send us a command? lets process it. 
			ProcessExternalCommands();
			
			//update all states, important.

			StateUpdates();

			//zoning stuff happens here no iszoned checks should be done before this point.
			RefreshCaches();
			
			//don't eat stat food even if paused!
			Basics.CheckFood();
			//kickout after updates if paused
			if (IsPaused()) return;
			//stunned, no sense in processing

			EventProcessor.ProcessEventsInQueues("/backoff");
			EventProcessor.ProcessEventsInQueues("/assistme");


			if (MQ.Query<bool>("${Me.Stunned}")) return;
			if (MQ.Query<bool>("${Me.Invulnerable}")) return; //can't do anything anyway

			EventProcessor.ProcessEventsInQueues("/nowcast");

			if (MQ.Query<Int32>("${Me.CurrentHPs}") < 1) return; //we are dead
			if (MQ.Query<bool>("${Me.Feigning}") && E3.CharacterSettings.IfFDStayDown) return;

			//global action taken key, used by adv settings
			//if true, adv settings will stop processing for this loop.
			ActionTaken = false;
			BeforeAdvancedSettingsCalls();
			if (Zoning.IsZoned()) return;

			if (!_amIDead)
			{
				if (!ActionTaken)
				{
					//All the advanced Ini stuff here
					AdvancedSettingsCalls();
				}
				AfterAdvancedSettingsCalls();

				//attribute class calls
				ClassMethodCalls();
			}
			else
			{
				//follow/rez/etc
				ClassMethodCalls();
			}
			//final cleanup/actions after the main loop has done processing
			FinalCalls();
        }

        private static void BeforeAdvancedSettingsCalls()
		{

			if (PctHPs < 98)
			{
				Heals.Check_LifeSupport();
			}
			

			if (!_amIDead)
			{
				//use burns if able, this is high as some heals need burns as well
				Burns.UseBurns();
				//do the basics first
				//first and formost, do healing checks
				if ((CurrentClass & Data.Class.Priest) == CurrentClass)
				{
					ActionTaken = false;
					Heals.Check_Heals();
					Basics.CheckManaResources();
					if (ActionTaken) return; //we did a heal, kick out as we may need to do another heal.
				}
				//instant buffs have their own shouldcheck, need it snappy so check quickly.
				BuffCheck.BuffInstant(E3.CharacterSettings.InstantBuffs);

				
				Assist.Process();
			}
			Rez.Process();

		}
		private static void AdvancedSettingsCalls()
		{
			//using (Log.Trace("AdvMethodCalls"))
			{
				//rembmer check_heals is auto inserted, should probably just pull out here
				List<string> _methodsToInvokeAsStrings;
				if (AdvancedSettings.ClassMethodsAsStrings.TryGetValue(CurrentShortClassString, out _methodsToInvokeAsStrings))
				{
					foreach (var methodName in _methodsToInvokeAsStrings)
					{
						if (Zoning.IsZoned()) return;
						Burns.UseBurns();
						//if an action was taken, start over
						if (ActionTaken)
						{
							break;
						}
						Action methodToInvoke;
						if (AdvancedSettings.MethodLookup.TryGetValue(methodName, out methodToInvoke))
						{
							methodToInvoke.Invoke();
						}
						//check backoff
						//check nowcast
						
					}
					EventProcessor.ProcessEventsInQueues();
				}
			}
		}
		
		private static void AfterAdvancedSettingsCalls()
		{
			if (Zoning.IsZoned()) return;
			EventProcessor.ProcessEventsInQueues("/backoff");
			EventProcessor.ProcessEventsInQueues("/assistme");

			Assist.Process();

			//process any requests commands from the UI.
			PubClient.ProcessRequests();
			
			
			//bard song player
			if (E3.CurrentClass == Data.Class.Bard)
			{
				Bard.Check_AutoMez();
				Bard.check_BardSongs();
			}
		}
		private static List<String> ClassCallKeys = new List<string>();
		private static void ClassMethodCalls()
		{

			//class attribute method calls, call them all!
			//in case any of them change the target, put it back after called
			Int32 orgTargetID = MQ.Query<Int32>("${Target.ID}");

			//using (Log.Trace("ClassMethodCalls"))
			{

				ClassCallKeys.Clear();
				foreach(var kvp in AdvancedSettings.ClassMethodLookup)
				{
					ClassCallKeys.Add(kvp.Key);
				}
				//lets do our class methods, this is last because of bards
				foreach (var ckey in ClassCallKeys)
				{
					if (Zoning.IsZoned()) return;
					Burns.UseBurns();
					//using (Log.Trace($"ClassMethodCalls-{kvp.Key}-Main"))
					{
						if(AdvancedSettings.ClassMethodLookup.TryGetValue(ckey,out var method))
						{
							method.Invoke();

						}
					}
					EventProcessor.ProcessEventsInQueues();
				}
				//perf penality for calling this many, its not free, so don't do it in a loop.
				//EventProcessor.ProcessEventsInQueues("/nowcast");
				//EventProcessor.ProcessEventsInQueues("/backoff");
				//EventProcessor.ProcessEventsInQueues("/assistme");
				e3util.PutOriginalTargetBackIfNeeded(orgTargetID);
			}


		}
		private static void FinalCalls()
		{

			if (Zoning.IsZoned()) return;
			if (!_amIDead)
			{
				using (Log.Trace("LootProcessing"))
				{
					Loot.Process();
				}
				//instant buffs have their own shouldcheck, need it snappy so check quickly.
				BuffCheck.BuffInstant(E3.CharacterSettings.InstantBuffs);

			}

			//were modifications made to the settings files?
			CheckModifiedSettings();
		}
		private static void CheckModifiedSettings()
        {
            if (!e3util.ShouldCheck(ref _nextReloadSettingsCheck, _nextReloadSettingsInterval)) return;


			if (GlobalIfs.ShouldReload())
			{
				E3.Bots.Broadcast("\aoAuto-Reloading Global Ifs/Character settings settings file...");
				E3.GlobalIfs = new GlobalIfs();
				CharacterSettings = new CharacterSettings();
				Loot.Reset();
				GiveMe.Reset();
				Burns.Reset();
				Bard.RestartMelody();
				Setup.GetExposedDataMappedToDictionary();
				E3.Bots.Broadcast("\aoComplete!");
			}
			else if (CharacterSettings.ShouldReload())
            {
                E3.Bots.Broadcast("\aoAuto-Reloading Character settings file...");
                CharacterSettings = new CharacterSettings();
                Loot.Reset();
                GiveMe.Reset();
				Burns.Reset();
				Bard.RestartMelody();
				Setup.GetExposedDataMappedToDictionary();
				E3.Bots.Broadcast("\aoComplete!");
               
            }

            if (GlobalCursorDelete.ShouldReload())
            {
                E3.Bots.Broadcast("\aoAuto-Reloading Global Cursor Delete/Character settings settings file...");
                E3.GlobalCursorDelete = new GlobalCursorDelete();
                CharacterSettings = new CharacterSettings();
                Loot.Reset();
                GiveMe.Reset();
				Burns.Reset();
				Bard.RestartMelody();
				Setup.GetExposedDataMappedToDictionary();
				E3.Bots.Broadcast("\aoComplete!");
            }

            if (GeneralSettings.ShouldReload())
            {
                E3.Bots.Broadcast("\aoAuto-Reloading General settings file...");
                GeneralSettings = new GeneralSettings();
                Loot.Reset();
                E3.Bots.Broadcast("\aoComplete!");
            }
            if (Zoning.TributeDataFile.ShouldReload())
            {
                E3.Bots.Broadcast("\aoAuto-Reloading Tribute settings file...");
                Zoning.TributeDataFile.LoadData();
                Zoning.TributeDataFile.ToggleTribute();
                E3.Bots.Broadcast("\aoComplete!");
            }
			if (Loot.LootStackableSettings.ShouldReload())
			{
				E3.Bots.Broadcast("\aoAuto-Reloading Loot Stackable Settings...");
				Loot.LootStackableSettings.LoadData();
				E3.Bots.Broadcast("\aoComplete!");
			}
		}
       
		public static bool IsPaused()
        {
            EventProcessor.ProcessEventsInQueues("/e3p");

            if (Basics.IsPaused)
            {
                return true;
            }
            return false;
        }
		/// <summary>
		/// This is used during thigns like casting, while we are delaying a ton
		/// so that we can keep things 'up to date' such as hp, invs status, pet name, etc. 
		/// 
		/// </summary>
		/// 
		private static Int64 _nextStateUpdateCheckTime = 0;
		//needs to be fast to be able to show a new buff has landed
		private static Int64 _nextBuffUpdateCheckTime = 0;
		private static Int64 _nextSlowUpdateCheckTime = 0;
		private static Int64 _nextStackingUpdateCheckTime = 0;
		private static Int64 _nextStackingUpdateCheckRate = 3000;
		private static Int64 _nextMiscUpdateCheckTime = 0;
		private static Int64 _nextMemoryUpdateCheckTime = 0;
		private static Int64 _nextMemoryUpdateCheckRate = 2000;
		private static Int64 _MiscUpdateCheckRate = 100;

	
		//qick hack to prevent calling state update... while in state updates. 
		public static bool InStateUpdate = false;

		public static void StateUpdates_Memory()
		{
			double eqprocessMemoryMB = 0;
			if (Core._MQ2MonoVersion > 0.40M && !Debugger.IsAttached)
			{
				eqprocessMemoryMB = Core.mq_Memory_GetPageFileSize();
			}
			Process currentProcess = System.Diagnostics.Process.GetCurrentProcess();
			DateTime startTime = currentProcess.StartTime;
			// Get the private memory size (commit size) in bytes
			long privateMemoryBytes = GC.GetTotalMemory(false);
			// Convert to Kilobytes (KB) for easier reading
			double privateMemoryMb = privateMemoryBytes / 1024f / 1024;

			PubServer.AddTopicMessage("${Me.Memory_CSharp}", $"{Math.Round(privateMemoryMb,2)}");
			PubServer.AddTopicMessage("${Me.Memory_EQPageFile}", $"{Math.Round(eqprocessMemoryMB,2)}");
			PubServer.AddTopicMessage("${Me.Memory_EQStartTime}", $"{startTime.ToString()}");

		}
		
		[ExposedData("Core", "BuffsThatMightBeCastOnMe")]
		public static Dictionary<Int32,(int,int)> _buffsThatMightBeCastOnMe = new Dictionary<Int32, (int, int)>();
		[ExposedData("Core", "BuffsThatMightBeCastOnMyPet")]
		public static Dictionary<Int32, (int, int)> _buffsThatMightBeCastOnMyPet = new Dictionary<Int32, (int, int)>();
		public static void StateUpdates_ConfiguredBuffsStacking()
		{
			_buffsThatMightBeCastOnMe.Clear();
			_buffsThatMightBeCastOnMyPet.Clear();
			//check each id from every single toon's buffs and see if they will stack with what you have. 

			var botsConnected = E3.Bots.BotsConnected();
		
			foreach (var bot in botsConnected)
			{
				List<Int32> registeredBuffs = E3.Bots.BuffRegisteredList(bot);

				foreach(var buff in registeredBuffs)
				{
					if(!_buffsThatMightBeCastOnMe.ContainsKey(buff))
					{
						_buffsThatMightBeCastOnMe.Add(buff,(0,0));
					}
				}

				List<Int32> registeredPetBuffs = E3.Bots.BuffPetRegisteredList(bot);

				foreach (var buff in registeredPetBuffs)
				{
					if (!_buffsThatMightBeCastOnMyPet.ContainsKey(buff))
					{
						_buffsThatMightBeCastOnMyPet.Add(buff, (0, 0));
					}
				}
			}
			Int32 maxbuffsCount = MQ.Query<Int32>("${Me.MaxBuffSlots}");
			Int32 currentBuffCount = MQ.Query<Int32>("${Me.BuffCount}");
			//okay now we should have all the buffs that 'might' be cast on me, lets check to see if it will stack.
			foreach (var spellid in _buffsThatMightBeCastOnMe.Keys.ToList())
			{
				bool willStack = MQ.Query<bool>($"${{Spell[{spellid}].WillLand}}");
				Int32 buffID_ClashWith = 0;
				if(!willStack)
				{
					if (currentBuffCount == maxbuffsCount)
					{
						buffID_ClashWith = -1;
					}
					else
					{
						unsafe
						{
							int length;
							byte* p = MQ.GetMyBuffDataPtr(out length);
							ReadOnlySpan<byte> data = new ReadOnlySpan<byte>(p, length);
							//ID,CasterID,Duration,HitCount,SpellType,CounterType,CounterTotal,IsSong
							int dataStartingLength = data.Length;
							for (int i = 0; i < e3util.MaxBuffSlots; i++)
							{
								Int32 buffID = MemoryMarshal.Read<Int32>(data);
								data = data.Slice(4);
								Int32 casterId = MemoryMarshal.Read<Int32>(data);
								data = data.Slice(4);
								Int32 duration = MemoryMarshal.Read<Int32>(data);
								data = data.Slice(4);

								Int32 hitcount = MemoryMarshal.Read<Int32>(data);
								data = data.Slice(4);
								Int32 spellType = MemoryMarshal.Read<Int32>(data);
								data = data.Slice(4);
								Int32 counterType = MemoryMarshal.Read<Int32>(data);
								data = data.Slice(4);
								Int32 counterTotal = MemoryMarshal.Read<Int32>(data);
								data = data.Slice(4);
								bool IsSong = MemoryMarshal.Read<bool>(data);
								data = data.Slice(1);

								if (buffID > 0)
								{
									bool stacksWith = MQ.Query<Boolean>($"${{Spell[{spellid}].StacksWith[{buffID}]}}");
									if (!stacksWith)
									{
										buffID_ClashWith = buffID;
										break;
									}
								}
								if (dataStartingLength - data.Length >= length)
								{
									//	MQ.Write($"End of array at {dataStartingLength - data.Length}");
									break;
								}
								//MQ.Write($"ID:{ID} CID:{casterId} D:{duration} hc:{hitcount} st:{spellType} ct:{counterType} ctotal:{counterTotal} song:{IsSong}");

							}
							if(buffID_ClashWith==0)
							{
								for (int i = 0; i < e3util.MaxSongSlots; i++)
								{
									Int32 buffID = MemoryMarshal.Read<Int32>(data);

									data = data.Slice(4);
									Int32 casterId = MemoryMarshal.Read<Int32>(data);
									data = data.Slice(4);
									Int32 duration = MemoryMarshal.Read<Int32>(data);
									data = data.Slice(4);
									Int32 hitcount = MemoryMarshal.Read<Int32>(data);
									data = data.Slice(4);
									Int32 spellType = MemoryMarshal.Read<Int32>(data);
									data = data.Slice(4);
									Int32 counterType = MemoryMarshal.Read<Int32>(data);
									data = data.Slice(4);
									Int32 counterTotal = MemoryMarshal.Read<Int32>(data);
									data = data.Slice(4);
									bool IsSong = MemoryMarshal.Read<bool>(data);
									data = data.Slice(1);
									//MQ.Write($"ID:{ID} CID:{casterId} D:{duration} hc:{hitcount} st:{spellType} ct:{counterType} ctotal:{counterTotal} song:{IsSong}");

									if (buffID > 0)
									{
										bool stacksWith = MQ.Query<Boolean>($"${{Spell[{spellid}].StacksWith[{buffID}]}}");
										if (!stacksWith)
										{
											buffID_ClashWith = buffID;
											break;
										}
									}

									if (dataStartingLength - data.Length >= length)
									{
										//	MQ.Write($"End of array at {dataStartingLength - data.Length}");
										break;
									}
								}
							}
						}
					}
				}
				_buffsThatMightBeCastOnMe[spellid] = willStack?(1,0):(0,buffID_ClashWith);
			}

			if (MQ.Query<bool>("${Me.Pet.ID}"))
			{
				foreach (var spellid in _buffsThatMightBeCastOnMyPet.Keys.ToList())
				{
					bool willStack = MQ.Query<bool>($"${{Spell[{spellid}].WillLandPet}}");
					Int32 buffID_ClashWith = 0;
					if (!willStack)
					{
						if (currentBuffCount == maxbuffsCount)
						{
							buffID_ClashWith = -1;
						}
						else
						{
							unsafe
							{
								int length;
								byte* p = MQ.GetPetBuffDataPtr(out length);

								if(length>0)
								{
									ReadOnlySpan<byte> data = new ReadOnlySpan<byte>(p, length);
									int dataStartingLength = data.Length;
									//reason we are using maxpetbuff slots that is generally 30, is because of WillLandPet is limited
									//to the pet window anyway, so no need reading past that.
									for (int i = 0; i < e3util.MaxPetBuffSlots; i++)
									{
										Int32 buffID = MemoryMarshal.Read<Int32>(data);
										data = data.Slice(4);
										Int32 duration = MemoryMarshal.Read<Int32>(data);
										data = data.Slice(4);
										Int32 spellType = MemoryMarshal.Read<Int32>(data);
										data = data.Slice(4);

										//MQ.Write($"ID:{ID} D:{duration}  st:{spellType}");
										if (buffID > 0)
										{
											bool stacksWith = MQ.Query<Boolean>($"${{Spell[{spellid}].StacksWith[{buffID}]}}");
											if (!stacksWith)
											{
												buffID_ClashWith = buffID;
												break;
											}
										}
										if (dataStartingLength - data.Length >= length)
										{
											//	MQ.Write($"End of array at {dataStartingLength - data.Length}");
											break;
										}

									}
								}
							}
						}
					}
					_buffsThatMightBeCastOnMyPet[spellid] = willStack ? (1, 0) : (0, buffID_ClashWith);
				}
			}
			
			//now lets publish them out!
			unsafe
			{
				ValueStringBuilder buffInfoStringBuilder = new ValueStringBuilder(200);
				try
				{
					bool firstEntry = true;

					foreach (var pair in _buffsThatMightBeCastOnMe)
					{
						if(!firstEntry) buffInfoStringBuilder.Append(":");
						buffInfoStringBuilder.Append(e3util.GetIntStr(pair.Key)); //spellid we are comparing
						buffInfoStringBuilder.Append(",");
						buffInfoStringBuilder.Append(e3util.GetIntStr(pair.Value.Item1));//true/false for willstack
						buffInfoStringBuilder.Append(",");
						buffInfoStringBuilder.Append(e3util.GetIntStr(pair.Value.Item2));//spell id that it clashed against
						firstEntry = false;
					}
					var payload = buffInfoStringBuilder.ReturnCopyBufferFromPool(out int length);
					PubServer.AddTopicMessageFromPool("${Me.BuffsToApply_StackingResult}", payload, length);

					firstEntry = true;
					buffInfoStringBuilder.Reset();
					foreach (var pair in _buffsThatMightBeCastOnMyPet)
					{
						if (!firstEntry) buffInfoStringBuilder.Append(":");
						buffInfoStringBuilder.Append(e3util.GetIntStr(pair.Key)); //spellid we are comparing
						buffInfoStringBuilder.Append(",");
						buffInfoStringBuilder.Append(e3util.GetIntStr(pair.Value.Item1));//true/false for willstack
						buffInfoStringBuilder.Append(",");
						buffInfoStringBuilder.Append(e3util.GetIntStr(pair.Value.Item2));//spell id that it clashed against
						firstEntry = false;
					}
					payload = buffInfoStringBuilder.ReturnCopyBufferFromPool(out length);
					PubServer.AddTopicMessageFromPool("${Me.Pet_BuffsToApply_StackingResult}", payload, length);
				}
				finally
				{
					buffInfoStringBuilder.Dispose();
				}
			}
		}
		[ExposedData("Core", "ConfiguredBuffs")]
		static HashSet<Int32> _spellsToBuffWith = new HashSet<int>();
		[ExposedData("Core", "ConfiguredPetBuffs")]
		static HashSet<Int32> _spellsToBuffPetsWith = new HashSet<int>();
		public static void StateUpdates_ConfiguredBuffs()
		{
			_spellsToBuffWith.Clear();
			//we are going to publish out all the buffs we are configured to use, so that other toons will publish out if they stack.
			//combat buffs
			
			foreach(var buff in E3.CharacterSettings.CombatBuffs)
			{	
				if(!_spellsToBuffWith.Contains(buff.SpellID))
				{
					_spellsToBuffWith.Add(buff.SpellID);

				}
			}
			foreach (var buff in E3.CharacterSettings.AssistBuffs)
			{
				if (!_spellsToBuffWith.Contains(buff.SpellID))
				{
					_spellsToBuffWith.Add(buff.SpellID);

				}
			}
			foreach (var buff in E3.CharacterSettings.BotBuffs)
			{
				if (!_spellsToBuffWith.Contains(buff.SpellID))
				{
					_spellsToBuffWith.Add(buff.SpellID);

				}
			}

			foreach (var buff in E3.CharacterSettings.PetBuffs)
			{
				if (!_spellsToBuffPetsWith.Contains(buff.SpellID))
				{
					_spellsToBuffPetsWith.Add(buff.SpellID);

				}
			}
			foreach (var buff in E3.CharacterSettings.PetOwnerBuffs)
			{
				if (!_spellsToBuffPetsWith.Contains(buff.SpellID))
				{
					_spellsToBuffPetsWith.Add(buff.SpellID);

				}
			}
			unsafe
			{
				ValueStringBuilder buffInfoStringBuilder = new ValueStringBuilder(200);
				try
				{
					foreach(Int32 spellid in _spellsToBuffWith)
					{
						buffInfoStringBuilder.Append(e3util.GetIntStr(spellid));
						buffInfoStringBuilder.Append(":");
					}
					var payload = buffInfoStringBuilder.ReturnCopyBufferFromPool(out int length);
					PubServer.AddTopicMessageFromPool("${Me.BuffsToApply}", payload, length);

					buffInfoStringBuilder.Reset();
					foreach (Int32 spellid in _spellsToBuffPetsWith)
					{
						buffInfoStringBuilder.Append(e3util.GetIntStr(spellid));
						buffInfoStringBuilder.Append(":");
					}
					payload = buffInfoStringBuilder.ReturnCopyBufferFromPool(out length);
					PubServer.AddTopicMessageFromPool("${Me.Pet.BuffsToApply}", payload, length);
				}
				finally
				{
					buffInfoStringBuilder.Dispose();
				}
			}
		}
		public static void StateUpdates_Counters()
		{
			
			PubServer.AddTopicMessage("${Me.TotalCounters}", MQ.Query<string>("${Debuff.Count}"));
			PubServer.AddTopicMessage("${Me.CountersPoison}", MQ.Query<string>("${Debuff.Poisoned}"));
			PubServer.AddTopicMessage("${Me.CountersDisease}", MQ.Query<string>("${Debuff.Diseased}"));
			PubServer.AddTopicMessage("${Me.CountersCurse}", MQ.Query<string>("${Debuff.Cursed}"));
			PubServer.AddTopicMessage("${Me.CountersCorrupted}", MQ.Query<string>("${Debuff.Corrupted}"));
			PubServer.AddTopicMessage("${Me.Pet.TotalCounters}", MQ.Query<string>("${Debuff[pet].Count}"));
			PubServer.AddTopicMessage("${Me.Pet.CountersPoison}", MQ.Query<string>("${Debuff[pet].Poisoned}"));
			PubServer.AddTopicMessage("${Me.Pet.CountersDisease}", MQ.Query<string>("${Debuff[pet].Diseased}"));
			PubServer.AddTopicMessage("${Me.Pet.CountersCurse}", MQ.Query<string>("${Debuff[pet].Cursed}"));
			PubServer.AddTopicMessage("${Me.Pet.CountersCorrupted}", MQ.Query<string>("${Debuff[pet].Corrupted}"));

		}
		public static void StateUpdates_Misc()
		{
			bool inCombat =Basics.InCombat(skipBotCheck: true);
			string combatString = inCombat ? "True" : "False";
			
			PubServer.AddTopicMessage("${InCombat}", combatString);
			PubServer.AddTopicMessage("${Me.InCombat}", combatString);
			bool invulnerable = MQ.Query<bool>("${Me.Invulnerable}");
			string invulnerableString = invulnerable ? "True" : "False";

			PubServer.AddTopicMessage("${Me.Invulnerable}", invulnerableString);
			PubServer.AddTopicMessage("${EQ.CurrentFocusedWindowName}", MQ.GetFocusedWindowName());
			//PubServer.AddTopicMessage("${EQ.CurrentHoveredWindowName}", MQ.GetHoverWindowName());
			PubServer.AddTopicMessage("${Me.CurrentTargetID}", MQ.Query<string>("${Target.ID}"));
			ZoneID = MQ.Query<Int32>("${Zone.ID}");
			PubServer.AddTopicMessage("${Me.ZoneID}", e3util.GetIntStr(ZoneID));
			PubServer.AddTopicMessage("${Me.ZoneShortName}", MQ.Query<string>("${Zone.ShortName}"));
			PubServer.AddTopicMessage("${Me.Instance}", MQ.Query<string>("${Me.Instance}"));
			

		}
		public static void StateUpdates_Stats()
		{
			string loc_x = MQ.Query<string>("${Me.X}");
			string loc_y = MQ.Query<string>("${Me.Y}");
			string loc_z = MQ.Query<string>("${Me.Z}");
			PubServer.AddTopicMessage("${Me.X}", loc_x);
			PubServer.AddTopicMessage("${Me.Y}", loc_y);
			PubServer.AddTopicMessage("${Me.Z}", loc_z);
			double.TryParse(loc_x, out Loc_X);
			double.TryParse(loc_y, out Loc_Y);
			double.TryParse(loc_z, out Loc_Z);
			string mana = MQ.Query<string>("${Me.PctMana}");
			PubServer.AddTopicMessage("${Me.PctMana}", mana);
			string endurance = MQ.Query<string>("${Me.PctEndurance}");
			PubServer.AddTopicMessage("${Me.PctEndurance}", endurance);
			string hps = e3util.GetIntStr(PctHPs);
			PubServer.AddTopicMessage("${Me.PctHPs}", hps);
			PubServer.AddTopicMessage("${Me.CurrentHPs}", MQ.Query<string>("${Me.CurrentHPs}"));
			PubServer.AddTopicMessage("${Me.CurrentMana}", MQ.Query<string>("${Me.CurrentMana}"));
			PubServer.AddTopicMessage("${Me.CurrentEndurance}", MQ.Query<string>("${Me.CurrentEndurance}"));
			Int32 pet_hps = MQ.Query<Int32>("${Me.Pet.CurrentHPs}");
			PubServer.AddTopicMessage("${Me.Pet.CurrentHPs}", e3util.GetIntStr(pet_hps));
		}
		public static void StateUpdates_BuffInformation()
		{
			if (Core._MQ2MonoVersion >= 0.411m)
			{
				Int32 length = 0;
				Int32 buffCount = 0;
				Int32 songCount = 0;
				char[] payload = e3util.GetBuffDataForPubSubHighPerf(out length,out buffCount,out songCount);
				PubServer.AddTopicMessageFromPool("${Me.BuffInfo}", payload, length);
				payload = e3util.GetPetBuffDataForPubSubHighPerf(out length);
				PubServer.AddTopicMessageFromPool("${Me.PetBuffInfo}", payload,length);
			}
			else
			{
				PubServer.AddTopicMessage("${Me.BuffInfo}", e3util.GenerateBuffInfoForPubSub());
				PubServer.AddTopicMessage("${Me.PetBuffInfo}", e3util.GeneratePetBuffInfoForPubSub());

			}
		}
		public static void StateUpdates_AAInformation()
		{
			PubServer.AddTopicMessage("${Me.AAPoints}", MQ.Query<string>("${Me.AAPoints}"));
			PubServer.AddTopicMessage("${Me.AAPointsAssigned}", MQ.Query<string>("${Me.AAPointsAssigned}"));
			PubServer.AddTopicMessage("${Me.AAPointsSpent}", MQ.Query<string>("${Me.AAPointsSpent}"));
			PubServer.AddTopicMessage("${Me.AAPointsTotal}", MQ.Query<string>("${Me.AAPointsTotal}"));
		}
		public static void ProcessExternalCommands()
		{
			if (!e3util.ShouldCheck(ref _processCommandsTimeStamp, _processCommandsInterval)) return;
			NetMQServer.SharedDataClient.ProcessCommands(); //recieving data
			//e3util.ProcessE3BCCommands(); //send out data we may have queued up for /e3bc commands
			EventProcessor.ProcessEventsInQueues();
			RouterServer.ProcessRequests();//process any tlo request from the UI, or anything really.
			////process any commands we need to process from the UI
			PubClient.ProcessRequests();
		}
		public static void StateUpdates()
        {

			try
			{
				using(var mqlock = MQ.GetDelayLock())
				{
					//this is important so that we do not get caught up in recursion during a Delay as delay can call this. 
					InStateUpdate = true;
					PctHPs = MQ.Query<int>("${Me.PctHPs}");
					IsInvis = MQ.Query<bool>("${Me.Invis}");
					IsInvul = MQ.Query<bool>("${Me.Invulnerable}");
					CurrentId = MQ.Query<int>("${Me.ID}");
					CurrentInCombat = Basics.InCombat();
					
					//record position of anyone we are following
					Movement.RecordPositions();

					E3ImGUI.ProcessMQCommands();
					//hp, mana, counters, etc, should send out quickly, but no more than say 50 milliseconds
					if (e3util.ShouldCheck(ref _nextStateUpdateCheckTime, E3.CharacterSettings.CPU_PublishStateDataInMS))
					{
						StateUpdates_Stats();
					}

					//other stuff not quite so quickly
					if (e3util.ShouldCheck(ref _nextMiscUpdateCheckTime, E3.CharacterSettings.CPU_PublishMiscDataInMS))
					{
						StateUpdates_Misc();
					}

					//expensive only send out once per second?
					if (e3util.ShouldCheck(ref _nextBuffUpdateCheckTime, E3.CharacterSettings.CPU_PublishBuffDataInMS))
					{
						StateUpdates_BuffInformation();
						StateUpdates_Counters();
					}

					if (e3util.ShouldCheck(ref _nextMemoryUpdateCheckTime, _nextMemoryUpdateCheckRate))
					{
						StateUpdates_Memory();
					}
					if(e3util.ShouldCheck(ref _nextStackingUpdateCheckTime, _nextStackingUpdateCheckRate))
					{
						StateUpdates_ConfiguredBuffs();
						StateUpdates_ConfiguredBuffsStacking();
					}
					//not horribly important stuff, can just be sent out whever, currently once per second
					if (e3util.ShouldCheck(ref _nextSlowUpdateCheckTime, E3.CharacterSettings.CPU_PublishSlowDataInMS))
					{
						if (MQ.Query<bool>("${MoveUtils.GM}"))
						{
							MQ.Cmd("/squelch /stick imsafe");
							E3.Bots.Broadcast("GM Safe kicked in, turning it off");
						}
						StateUpdates_AAInformation();
						if (Core._MQ2MonoVersion >= 0.412m || Debugger.IsAttached)
						{
							unsafe
							{
								int length;
								byte* p;
								p = MQ.GetXtargetDataPtr(out length);
								ReadOnlySpan<byte> data = new ReadOnlySpan<byte>(p, length);
								Int32 xtargetMaxAggro = e3util.GetXTargetMaxAggro(data);
								if (xtargetMaxAggro < 0) xtargetMaxAggro = 0;
								PubServer.AddTopicMessage("${Me.XTargetMaxAggro}", e3util.GetIntStr(xtargetMaxAggro));
								Int32 xtargetMinAggro = e3util.GetXTargetMinAggro(data);
								if (xtargetMinAggro < 0) xtargetMinAggro = 0;
								PubServer.AddTopicMessage("${Me.XTargetMinAggro}", e3util.GetIntStr(xtargetMinAggro));
							}

						}
						else
						{
							Int32 xtargetMaxAggro = e3util.GetXtargetMaxAggro();
							if (xtargetMaxAggro < 0) xtargetMaxAggro = 0;
							PubServer.AddTopicMessage("${Me.XTargetMaxAggro}", e3util.GetIntStr(xtargetMaxAggro));
							Int32 xtargetMinAggro = e3util.GetXtargetMinAggro();
							if (xtargetMinAggro < 0) xtargetMinAggro = 0;
							PubServer.AddTopicMessage("${Me.XTargetMinAggro}", e3util.GetIntStr(xtargetMinAggro));
						}


						string activeDisc = MQ.Query<string>("${Me.ActiveDisc}");

						Int32 timeInTicksForDisc = 0;
						if (activeDisc != "NULL")
						{
							timeInTicksForDisc = MQ.Query<Int32>("${Me.ActiveDisc.Duration}");
						}
						else
						{
							activeDisc = "";
						}
						PubServer.AddTopicMessage("${Me.ActiveDisc}", activeDisc);
						PubServer.AddTopicMessage("${Me.ActiveDiscTimeLeft}", e3util.GetIntStr(timeInTicksForDisc * 6));
						Decimal discPercentage = MQ.Query<Decimal>("${Window[CombatAbilityWnd].Child[CAW_CombatEffectTimeRemainingGauge].Value}");
						PubServer.AddTopicMessage("${Me.ActiveDiscPerentTimeLeft}", e3util.GetDecimalString(discPercentage));
						PubServer.AddTopicMessage("${Me.IsInvis}", IsInvis ? "true" : "false");

						Int32 pctAggr = MQ.Query<Int32>("${Me.PctAggro}");
						if (pctAggr < 0) pctAggr = 0;
						PubServer.AddTopicMessage("${Me.PctAggro}", e3util.GetIntStr(pctAggr));

					
						//lets query the data we are configured to send out extra
						if (E3.CharacterSettings.E3BotsPublishData.Count > 0)
						{
							foreach (var pair in E3.CharacterSettings.E3BotsPublishData)
							{
								//to parse out custom values
								string valueToCheck = Casting.Ifs_Results(pair.Value);
								string resultvalue = MQ.Query<string>(valueToCheck);
								PubServer.AddTopicMessage(pair.Key, resultvalue);
							}
						}
						string nameOfPet = MQ.Query<string>("${Me.Pet.CleanName}");
						if (nameOfPet != "NULL")
						{
							//set the pet name
							CurrentPetName = nameOfPet;
							PubServer.AddTopicMessage("${Me.Pet.CleanName}", CurrentPetName);
						}
						string nameOfMerc = MQ.Query<string>("${Mercenary.CleanName}");
						if (nameOfMerc != "NULL")
						{
							//set the pet name
							CurrentMercName = nameOfMerc;
							PubServer.AddTopicMessage("${Mercenary.CleanName}", CurrentMercName);
						}
						E3.IsMoving = MQ.Query<bool>("${Me.Moving}");
						if (E3.IsMoving)
						{
							LastMovementTimeStamp = Core.StopWatch.ElapsedMilliseconds;
						}
						E3.IsFD = MQ.Query<bool>("${Me.Feigning}");
						if (E3.IsFD)
						{
							LastFDTimeStamp = Core.StopWatch.ElapsedMilliseconds;
						}
						
					}
				}
			}
			catch(Exception ex)
			{
				MQ.Write("Error:" + ex.Message + " stack:" + ex.StackTrace);
			}
            finally
            {
                InStateUpdate = false;
            }
			
           
        }
        private static void RefreshCaches()
		{
			//sometimes the zoning doesn't update like it should
			//making super sure zone changes are caught.
			var currentZone = MQ.Query<Int32>("${Zone.ID}");
			bool hasTarget = MQ.Query<Boolean>("${Target.ID}");
			if(hasTarget)
			{
				TimeSinceNoTarget = 0;
			}
			else
			{
				if(TimeSinceNoTarget==0)
				{
					TimeSinceNoTarget = Core.StopWatch.ElapsedMilliseconds;
				}
			}
				Zoning.Zoned(currentZone);
			////////////

			Zoning.ProcessZoneIfNeeded();
			Spawns.RefreshList();
			Casting.RefreshGemCache();
            Basics.RefreshGroupMembers();
			Basics.RefreshRaidMembers();
			
        }
		public static void ReInit()
		{
			string classValue = e3util.ClassNameFix(MQ.Query<string>("${Me.Class}"));
			Enum.TryParse(classValue, out CurrentClass);
			CurrentLongClassString = CurrentClass.ToString();
			CurrentShortClassString = Data.EQClasses.ClassLongToShort[CurrentLongClassString];
			if(e3util.IsEQLive())
			{
				e3util.MobMaxDebuffSlots = 200;
			}
		}
		
		private static void Init()
        {

            if (!IsInit)
			{
				
				BufferPool.SetCustomBufferPool(new ArrayBufferPool());
				//BufferPool.SetBufferManagerBufferPool(1024 * 1024 *10, (1024 *1024));
				MQ.ClearCommands();
                AsyncIO.ForceDotNet.Force();
				
				e3util.XtargetMax = MQ.Query<Int32>("${Me.XTargetSlots}");
				if (e3util.IsEQLive())
				{
					e3util.MobMaxDebuffSlots = 200;
				}
				Logging.TraceLogLevel = Logging.LogLevels.None; //log level we are currently at
                Logging.MinLogLevelTolog = Logging.LogLevels.Error; //log levels have integers assoicatd to them. you can set this to Error to only log errors. 
                Logging.DefaultLogLevel = Logging.LogLevels.Debug; //the default if a level is not passed into the _log.write statement. useful to hide/show things.
                MainProcessor.ApplicationName = "E3"; //application name, used in some outputs
                MonoCore.MQ.MaxMillisecondsToWork = 40;
                //max event count for each registered event before spilling over.
                EventProcessor.EventLimiterPerRegisteredEvent = 20;
                CurrentName = MQ.Query<string>("${Me.CleanName}");

                CurrentId = MQ.Query<int>("${Me.ID}");
                //do first to get class information
                

                CurrentName = MQ.Query<string>("${Me.CleanName}");
                ServerName = e3util.FormatServerName(MQ.Query<string>("${MacroQuest.Server}"));
                //deal with the Shadow Knight class issue.
                string classValue =e3util.ClassNameFix(MQ.Query<string>("${Me.Class}"));
                Enum.TryParse(classValue, out CurrentClass);
                CurrentLongClassString = CurrentClass.ToString();
                CurrentShortClassString = Data.EQClasses.ClassLongToShort[CurrentLongClassString];

                //Init the settings
                GeneralSettings = new Settings.GeneralSettings();

				NetMQServer.Init();
				if (Bots == null)
				{
                   	Bots = new SharedDataBots();
                }
				GlobalIfs = new GlobalIfs();
				GlobalCursorDelete = new GlobalCursorDelete();
				CharacterSettings = new Settings.CharacterSettings();
                AdvancedSettings = new Settings.AdvancedSettings();
			
				SetupLibPaths();
				string sqliteError = TrySqlite();
				if (sqliteError == null)
				{
					ResistSettings = new ResistDataFile();
					InventoryDataFile = new InventoryDataFile();
				}
				else
				{
					string where = Environment.OSVersion.Platform == PlatformID.Win32NT ? $"sqlite3.dll in:\ay{_libPath}" : "the system's libsqlite3";
					MQ.Write($"\ar Warning: SQLite isn't available (needs {where}\ar): {sqliteError}. SQlite Features disabled!");
				}
				//setup is done after the settings are setup.
				//as there is an order dependecy
				Setup.Init();
                IsInit = true;
                //MonoCore.Spawns.RefreshTimePeriodInMS = 500;
			}


        }
		[DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
		private static extern IntPtr LoadLibraryW(string fileName);

		//Windows: load libs\<bits>\sqlite3.dll by its full path, so Mono.Data.Sqlite's DllImport("sqlite3"), asked for
		//by name only, finds it already loaded. Hailstone takes PATH out of the DLL search
		//(SetDefaultDllDirectories(LOAD_LIBRARY_SEARCH_DEFAULT_DIRS)), so the PATH entry alone doesn't reach it there.
		//Elsewhere Mono's dllmap finds the system libsqlite3. Null when loaded (or not needed), else why not.
		private static string PreloadSqlite()
		{
			if (Environment.OSVersion.Platform != PlatformID.Win32NT) return null;
			string dll = _libPath + "sqlite3.dll";
			if (!File.Exists(dll)) return $"{dll} not found";
			if (LoadLibraryW(dll) == IntPtr.Zero) return $"LoadLibrary({dll}) failed, error {Marshal.GetLastWin32Error()}";
			return null;
		}
		//Opens an in-memory database to see if Mono.Data.Sqlite and its native sqlite3 load; null when they do.
		private static string TrySqlite()
		{
			string preloadError = PreloadSqlite();
			if (preloadError != null) return preloadError;
			try
			{
				OpenMemoryDatabase();
				return null;
			}
			catch (Exception ex)
			{
				//every exception in the chain with its type (a DllNotFoundException can arrive wrapped in a
				//TypeInitializationException). Not ex.ToString() or StackTrace: building a trace hangs in process.
				var parts = new List<string>();
				for (Exception e = ex; e != null; e = e.InnerException) parts.Add($"{e.GetType().Name}: {e.Message}");
				return String.Join(" -> ", parts);
			}
		}
		//Kept apart from TrySqlite so a missing Mono.Data.Sqlite assembly fails inside its try, when this is compiled, not before.
		[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
		private static void OpenMemoryDatabase()
		{
			using (var connection = new Mono.Data.Sqlite.SqliteConnection("Data Source=:memory:"))
			{
				connection.Open();
			}
		}
		private static void SetupLibPaths()
		{
			//setup the library path loading, mainly used for sqlite atm
			if (Core.CurrentClient == Core.ClientBuild.HailStone)
			{
				//Hailstone runs on Windows, Linux and macOS, so no hard-coded separators.
				//HSMono loads e3.dll from its per-character copy, e.g.
				//  C:\Projects\EQ\hailstone-client\build\x64\hailstone\plugins\HSMono\macros\e3\characters\Rekka\e3.dll
				//  or /home/me/hailstone/plugins/hsmono/macros/e3/characters/Rekka/e3.dll
				//(older HSMono: macros/e3/Rekka/e3.dll). The copy holds files only, so the native libraries are found in
				//libs/ beside the originals: <...>/macros/e3/libs/64bit/. The add-on ships them there.
				var assembly = Assembly.GetExecutingAssembly();
				//CodeBase, as before: it is where e3.dll was loaded from, even if the runtime shadow-copies it
				string dllFullPath = String.IsNullOrEmpty(assembly.CodeBase) ? assembly.Location : new Uri(assembly.CodeBase).LocalPath;
				string dllFolder = Path.GetDirectoryName(dllFullPath);

				//The e3 folder: the path up to and including its macros/e3 part (a whole folder name, not macros/e3next);
				//the dll's own folder when it was loaded from elsewhere.
				string e3Folder = Path.DirectorySeparatorChar + "macros" + Path.DirectorySeparatorChar + "e3";
				string e3Root = dllFolder;
				for (Int32 at = dllFolder.IndexOf(e3Folder, StringComparison.OrdinalIgnoreCase); at >= 0;
					at = dllFolder.IndexOf(e3Folder, at + 1, StringComparison.OrdinalIgnoreCase))
				{
					Int32 end = at + e3Folder.Length;
					if (end == dllFolder.Length || dllFolder[end] == Path.DirectorySeparatorChar)
					{
						e3Root = dllFolder.Substring(0, end);
						break;
					}
				}

				_libPath = Path.Combine(e3Root, "libs", Environment.Is64BitProcess ? "64bit" : "32bit") + Path.DirectorySeparatorChar;
				//Hailstone leaves PATH out of the DLL search, so PreloadSqlite loads sqlite3.dll from _libPath by its full path;
				//the PATH entry is kept for anything else here. Elsewhere Mono's dllmap points at the system libsqlite3.
				Environment.SetEnvironmentVariable("PATH", Environment.GetEnvironmentVariable("PATH") + Path.PathSeparator + _libPath);
			}
			else
			{
				string MQPath = MQ.Query<String>("${MacroQuest.Path}");

				if (!e3util.Is64Bit())
				{
					_libPath = MQPath + @"\mono\libs\32bit\";
				}
				else
				{
					_libPath = MQPath + @"\mono\libs\64bit\";

				}
				//temp add the path for just this process/app domain
				Environment.SetEnvironmentVariable("PATH", Environment.GetEnvironmentVariable("PATH") + ";" + _libPath);
			}
		}
		private static bool ShouldRun()
        {

            if (IsBadState)
            {
                return false;
            }

            return true;
        }
        public static void Shutdown()
        {
            IsBadState = true;
            AdvancedSettings.Reset();
            CharacterSettings = null;
            GeneralSettings = null;
            AdvancedSettings = null;
            Spawns.EmptyLists();
           

        }
        //test to see if we need to GC every 5 min to maintain proper memory profile
        private static void CheckGC()
        {
			//if (Basics.InCombat()) return;
			if (!e3util.ShouldCheck(ref _lastGCCollect, 300000)) return;
			GC.GetTotalMemory(true);
		}
		public static Int64 _processCommandsInterval = 500;
		public static Int64 _processCommandsTimeStamp = 0;
        public static bool ActionTaken = false;
        public static bool Following = false;
        public static long StartTimeStamp;
		[ExposedData("Core", "IsInit")]
		public static volatile bool IsInit = false;
		public static bool IsBadState = false;
        public static IMQ MQ = Core.mqInstance;
        public static Logging Log = Core.logInstance;
        public static Settings.CharacterSettings CharacterSettings = null;
		public static Settings.FeatureSettings.GlobalIfs GlobalIfs = null;
		public static Settings.FeatureSettings.GlobalCursorDelete GlobalCursorDelete = null;
		public static Settings.GeneralSettings GeneralSettings = null;
        public static Settings.AdvancedSettings AdvancedSettings = null;
		public static Settings.FeatureSettings.ResistDataFile ResistSettings= null;
		public static InventoryDataFile InventoryDataFile = null;

		public static IBots Bots = null;
        public static string CurrentName;
        public static Data.Class CurrentClass;
        public static string ServerName;
        public static string CurrentPetName = String.Empty;
		public static string CurrentMercName = String.Empty;
        public static bool CurrentInCombat = false;
        public static int CurrentId;
		[ExposedData("Core", "LastMovementTimeStamp")]
        public static Int64 LastMovementTimeStamp;
		[ExposedData("Core", "LastFDTimeStamp")]
		public static Int64 LastFDTimeStamp;
        public static string CurrentLongClassString;
        public static string CurrentShortClassString;
		public static System.Random Random = new System.Random();
		public static int PctHPs;
		public static int ZoneID;
		public static double Loc_X;
		public static double Loc_Y;
		public static double Loc_Z;
        public static ISpawns Spawns = Core.spawnInstance;
        public static bool IsInvis;
		public static bool IsInvul;
		public static bool IsMoving;
		public static bool IsFD;
		public static string _libPath = String.Empty;

		private static Int64 _nextReloadSettingsCheck = 0;
        private static Int64 _nextReloadSettingsInterval = 2000;
        private static Int64 _lastGCCollect = 0;
		public static Int64 TimeSinceNoTarget = 0;
		public volatile static bool NetMQ_PubServerThradRun = true;
		public volatile static bool NetMQ_SharedDataServerThreadRun = true;
		public volatile static bool NetMQ_RouterServerThradRun = true;
		public volatile static bool NetMQ_PubClientThradRun = true;

		public static MQBuild MQBuildVersion = MQBuild.EMU;


	}
	public enum MQBuild
	{
		Live=1,
		Test=2,
		Beta=3,
		EMU=4
	}
}
