using CommunityToolkit.HighPerformance.Buffers;
using E3Core.Processors;
using E3Core.Server;
using E3Core.Utility;
using MonoCore;
using System;
using System.Collections.Generic;
using static MonoCore.E3ImGUI;

namespace E3Core.UI.Windows.Hud
{
	public static partial class HudHubWindow
	{
		private static void RenderPetWindow()
		{
			var state = _state.GetState<State_PetBuffWindow>();
			RenderHudWindow(state, state.WindowAlpha, state.Locked, RefreshPetBuffInfo, RenderPetBuffTableSimple, 430, 450, 300, 150);
		}
		public static void RefreshPetBuffInfo()
		{

			var buffState = _state.GetState<State_PetBuffWindow>();

			if (!e3util.ShouldCheck(ref buffState.LastUpdated, buffState.LastUpdateInterval)) return;
			{
				buffState.BuffInfo.Clear();
				buffState.DeBuffInfo.Clear();
				string userTouse = E3.CurrentName;
				ShareDataEntry entry = E3.Bots.Query<ShareDataEntry>(userTouse, "${Me.PetBuffInfo}");
				if (entry == null) return;
				List<TableRow_BuffInfo> dataInfo = null;
				lock (entry)
				{
					if (entry.DataLength > 0)
					{
						//if (E3.CurrentName != userTouse) return;
						buffState.BuffInfo.Clear();
						ArraySegment<char> data = new ArraySegment<char>(entry.Data, 0, entry.DataLength);
						dataInfo = RefreshBuffInfo_ParseBuffData(data, _petBuffInfoCache);
					}
				}
				if (dataInfo != null)
				{
					//using (var RefreshBuffInfoSetData = E3.Log.Trace("RefreshBuffInfoSetData"))
					{
						foreach (var buffRow in dataInfo)
						{
							Int32 spellid = buffRow.SpellID;
							Int32 duration = buffRow.Duration;

							if (!buffState.BuffCache.ContainsKey(spellid))
							{
								string buffName = MQ.Query<string>($"${{Spell[{spellid}].Name}}");
								Int32 spellIcon = MQ.Query<Int32>($"${{Spell[{spellid}].SpellIcon}}");
								Int32 maxDuration = MQ.Query<Int32>($"${{Spell[{spellid}].Duration}}") * 6 * 1000;
								buffState.BuffCache.TryAdd(spellid, new BuffCacheEntry() { Name = buffName, SpellIcon = spellIcon, MaxDuration = maxDuration });
							}


							var cacheEntry = buffState.BuffCache[spellid];

							buffRow.Name = cacheEntry.Name;
							buffRow.iconID = cacheEntry.SpellIcon;
							buffRow.MaxDuration_Value = cacheEntry.MaxDuration;
							var buffTimeSpan = TimeSpan.FromMilliseconds(duration);
							var buffMaxSpan = TimeSpan.FromMilliseconds(cacheEntry.MaxDuration);
							if (duration < 0)
							{
								buffRow.Display_Duration = "Perminate";
								buffRow.HoverOver_Display_Duration = "Perminate";
							}
							else
							{
								if (buffTimeSpan.TotalHours > 1)
								{
									buffRow.Display_Duration = buffTimeSpan.ToString("hh\\:mm\\:ss");
									buffRow.Display_MaxDuration = buffMaxSpan.ToString("hh\\:mm\\:ss");
									buffRow.HoverOver_Display_Duration = $"{buffRow.Display_Duration} out of {buffRow.Display_MaxDuration}";
								}
								else
								{
									buffRow.Display_Duration = buffTimeSpan.ToString("mm\\:ss");
									buffRow.Display_MaxDuration = buffMaxSpan.ToString("mm\\:ss");
									buffRow.HoverOver_Display_Duration = $"{buffRow.Display_Duration} out of {buffRow.Display_MaxDuration}";

								}
							}
							buffRow.StateType = TableRow_BuffInfo.BuffStateType.Pet;
							buffRow.DurationColor = GetBuffDurationSeverityColor(duration);
							if (BuffCheck.BuffInfoCache.ContainsKey(spellid))
							{
								buffRow.Spell = BuffCheck.BuffInfoCache[spellid];
							}
							else
							{
								buffRow.Spell = null;
							}
							if (duration < 0)
							{
								buffRow.SimpleDuration = "(p)";
							}
							else if (buffTimeSpan.TotalHours >= 1)
							{
								buffRow.SimpleDuration = ((int)buffTimeSpan.TotalHours).ToString() + "h";
							}
							else if (buffTimeSpan.TotalMinutes >= 1)
							{
								buffRow.SimpleDuration = ((int)buffTimeSpan.TotalMinutes).ToString() + "m";
							}
							else
							{
								buffRow.SimpleDuration = ((int)buffTimeSpan.TotalSeconds).ToString() + "s";
							}
							if (duration < 160000d && duration > -1)
							{
								buffRow.DisplayName = buffRow.Name + $" ( {buffRow.SimpleDuration} )";

							}
							else
							{
								buffRow.DisplayName = buffRow.Name;
							}
							//put them into their proper collections

							if (buffRow.SpellType == 0)
							{
								if (buffRow.CounterTypeID == 0) buffRow.CounterType = "Disease";
								else if (buffRow.CounterTypeID == 1) buffRow.CounterType = "Poison";
								else if (buffRow.CounterTypeID == 2) buffRow.CounterType = "Curse";
								else if (buffRow.CounterTypeID == 3) buffRow.CounterType = "Corruption";

								if (buffRow.CounterNumberValue > 0)
								{
									buffRow.Display_CounterNumber = buffRow.CounterNumberValue.ToString();

								}
								buffState.DeBuffInfo.Add(buffRow);
							}
							else
							{
								buffState.BuffInfo.Add(buffRow);
							}
						}
					}

					//using (var RefreshBuffInfoSetData2 = E3.Log.Trace("RefreshBuffInfoSetData2"))
					{
						//okay buff data is all setup, lets put them into the proper collection for the UI to use.
						if (buffState.PreviousBuffs.Count > 0)
						{
							foreach (var buff in buffState.BuffInfo)
							{
								if (!buffState.PreviousBuffs.Contains(buff.SpellID))
								{
									buffState.NewBuffsTimeStamps[buff.SpellID] = Core.StopWatch.ElapsedMilliseconds;
								}
							}

						}
						buffState.PreviousBuffs.Clear();
						foreach (var buff in buffState.BuffInfo)
						{
							buffState.PreviousBuffs.Add(buff.SpellID);
						}
					}

				}
			}
		}
		private static void RenderPetBuffTableSimple()
		{
			var hubState = _state.GetState<State_PartyWindow>();
			var buffState = _state.GetState<State_PetBuffWindow>();

			float widthAvail = imgui_GetContentRegionAvailX();

			Int32 numberOfBuffsPerRow = (int)widthAvail / buffState.IconSize;

			if (numberOfBuffsPerRow < 1) numberOfBuffsPerRow = 1;
			if (buffState.DeBuffInfo.Count > 0)
			{
				using (var font = IMGUI_Fonts.Aquire())
				{
					font.PushFont(buffState.SelectedFont);
					font.PushFontSize(buffState.SelectedFontSize);
					imgui_Text("Pet Debuffs:");

				}
				using (var table = ImGUITable.Aquire())
				{
					int tableFlags = (int)(ImGuiTableFlags.ImGuiTableFlags_SizingFixedFit |
										  ImGuiTableFlags.ImGuiTableFlags_BordersOuter
										  );

					float tableHeight = Math.Max(150f, imgui_GetContentRegionAvailY());
					if (table.BeginTable("E3HubPetDebuffTableSimple", 1, tableFlags, 0f, 0))
					{
						imgui_TableSetupColumn_Default("Debuffs");
						List<TableRow_BuffInfo> currentStats = buffState.DeBuffInfo;
						Int32 counter = 0;
						foreach (var stats in currentStats)
						{
							if (counter % numberOfBuffsPerRow == 0)
							{
								imgui_TableNextRow();
								imgui_TableNextColumn();

							}
							else
							{
								imgui_SameLine(0, 0);
							}
							float x = imgui_GetCursorScreenPosX();
							float y = imgui_GetCursorScreenPosY();
							if (stats.Duration <= 12000) //if not a song
							{
								Int64 timeDelta = Core.StopWatch.ElapsedMilliseconds % 12000;
								long alpha = (Int64)(timeDelta * buffState.FadeRatio);

								imgui_GetWindowDrawList_AddRectFilled(x, y, x + buffState.IconSize, y + buffState.IconSize, GetColor(255, 0, 0, 255 - (uint)alpha));
								imgui_DrawSpellIconByIconIndex(stats.iconID, buffState.IconSize);
							}
							else
							{
								imgui_DrawSpellIconByIconIndex(stats.iconID, buffState.IconSize);
								if (buffState.NewBuffsTimeStamps.TryGetValue(stats.SpellID, out var ts))
								{
									Int64 timeDelta = Core.StopWatch.ElapsedMilliseconds - ts;



									long alpha = (Int64)(timeDelta * buffState.FadeRatio);

									if (alpha > 255) alpha = 255;
									imgui_GetWindowDrawList_AddRectFilled(x, y, x + buffState.IconSize, y + buffState.IconSize, GetColor(255, 0, 0, 255 - (uint)alpha));

									if (timeDelta > buffState.FadeTimeInMS) buffState.NewBuffsTimeStamps.Remove(stats.SpellID);

								}
							}

							using (var font = IMGUI_Fonts.Aquire())
							{
								font.PushFont(buffState.SelectedFont);
								font.PushFontSize(buffState.SelectedFontSize);

								if (!String.IsNullOrWhiteSpace(stats.SimpleDuration))
								{
									float newX = x + (float)(buffState.IconSize / 2) - (buffState.SelectedFontSize / 2);
									float newY = y + (float)((buffState.IconSize) - (buffState.SelectedFontSize));

									imgui_GetWindowDrawList_AddText(newX, newY, GetColor(255, 255, 255, 255), stats.SimpleDuration);

								}
								if (!String.IsNullOrWhiteSpace(stats.Display_CounterNumber))
								{
									imgui_GetWindowDrawList_AddText(x, y, GetColor(255, 255, 255, 255), stats.Display_CounterNumber);

								}
							}
							if (imgui_IsItemClicked((int)ImGuiMouseButton.Left) && stats.Spell != null)
							{
								var si_state = _state.GetState<State_SpellInfoWindow>();
								si_state.SpellInfo_Show = true;
								si_state.SpellInfo_Data = stats.Spell;
							}
							if (imgui_IsItemHovered())
							{
								using (var tooltip = ImGUIToolTip.Aquire())
								{
									imgui_Text($"Spell: {stats.Name}");
									imgui_Text($"SpellID: {stats.SpellID}");
									imgui_Text($"Duration: {stats.HoverOver_Display_Duration}");
									if (stats.Spell != null && stats.Spell.SpellEffects.Count > 0)
									{
										imgui_Separator();
										foreach (var effect in stats.Spell.SpellEffects)
										{
											if (!string.IsNullOrWhiteSpace(effect))
											{
												imgui_Text(effect);

											}
										}
									}
								}
							}
							counter++;
						}
					}
				}
				imgui_Separator();
			}

			if (buffState.BuffInfo.Count > 0)
			{
				string buffDisplay = String.Empty;
				Int32 keyCount = buffState.BuffInfo.Count + buffState.DeBuffInfo.Count;
				ValueStringBuilder sb = new ValueStringBuilder(64);
				try
				{
					sb.Append("Pet Buffs: (");
					sb.Append(e3util.GetIntStr(keyCount));
					sb.Append(")");
					buffDisplay = StringPool.Shared.GetOrAdd(sb.AsSpan());
				}
				finally
				{
					sb.Dispose();
				}
				using (var font = IMGUI_Fonts.Aquire())
				{
					font.PushFont(buffState.SelectedFont);
					font.PushFontSize(buffState.SelectedFontSize);
					imgui_Text(buffDisplay);

				}

				if (!String.IsNullOrWhiteSpace(hubState.SelectedToonForBuffs))
				{
					imgui_SameLine(0);
					imgui_Text(hubState.SelectedToonForBuffs);
				}

				{
					imgui_SameLine(0);
					float windowWidth = imgui_GetWindowWidth();
					imgui_SameLine(0);
					float availSpace = imgui_GetContentRegionAvailX();
					if (imgui_InvisibleButton("##PetBuffInfoSettingsInvisButton", availSpace, 20, (int)ImGuiMouseButton.Right | (int)ImGuiMouseButton.Left))
					{
					}
					using (var popup = ImGUIPopUpContext.Aquire())
					{
						if (popup.BeginPopupContextItem("##PetBuffgWindowSettingsPopup", ImGuiPopupFlags.MouseButtonRight))
						{
							RenderHudWindow_CommonMenuItems(buffState);

							using (var style = PushStyle.Aquire())
							{
								style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
								if (buffState.Locked)
								{
									if (imgui_MenuItem("UnLock"))
									{
										buffState.Locked = false;
									}
								}
								else
								{
									if (imgui_MenuItem("Lock"))
									{
										buffState.Locked = true;
									}
								}
							}

							imgui_Separator();
							using (var style = PushStyle.Aquire())
							{
								style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
								imgui_Text("Alpha");

							}

							string keyForInput = "##PetBuffWindow_alpha_set";
							imgui_SetNextItemWidth(100);
							if (imgui_InputInt(keyForInput, (int)(buffState.WindowAlpha * 255), 1, 20))
							{
								int updated = imgui_InputInt_Get(keyForInput);

								if (updated > 255)
								{
									updated = 255;

								}
								if (updated < 0)
								{
									updated = 0;

								}
								buffState.WindowAlpha = ((float)updated) / 255f;
							}
							imgui_Separator();
							using (var style = PushStyle.Aquire())
							{
								style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
								imgui_Text("Icon Size");

							}
							imgui_SetNextItemWidth(100);
							if (imgui_InputInt("##PetBuffWindow_icon_set", buffState.IconSize, 1, 20))
							{
								int updated = imgui_InputInt_Get("##PetBuffWindow_icon_set");

								if (updated > 100)
								{
									updated = 100;

								}
								if (updated < 25)
								{
									updated = 25;

								}
								buffState.IconSize = updated;
							}
							imgui_Separator();
							using (var style = PushStyle.Aquire())
							{
								style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
								imgui_Text("Font");
							}


							using (var combo = ImGUICombo.Aquire())
							{
								if (combo.BeginCombo("##Select_Font_for_PetBuffWindow", buffState.SelectedFont))
								{
									foreach (var pair in E3ImGUI.FontList)
									{
										bool sel = string.Equals(buffState.SelectedFont, pair.Key, StringComparison.OrdinalIgnoreCase);

										if (imgui_Selectable($"{pair.Key}", sel))
										{
											buffState.SelectedFont = pair.Key;
										}
									}
								}
							}
							imgui_Separator();
							keyForInput = "##PetBuffWindow_fontsize_set";

							using (var style = PushStyle.Aquire())
							{
								style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
								imgui_Text("Font Size");

							}
							imgui_SetNextItemWidth(100);
							if (imgui_InputInt(keyForInput, buffState.SelectedFontSize, 1, 20))
							{
								int updated = imgui_InputInt_Get(keyForInput);

								if (updated > 100)
								{
									updated = 100;

								}
								if (updated < 1)
								{
									updated = 1;

								}
								buffState.SelectedFontSize = updated;
								imgui_InputInt_Clear(keyForInput);
							}

							imgui_Separator();
							using (var style = PushStyle.Aquire())
							{
								style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
								imgui_Text("View Mode");
							}

							if (imgui_Checkbox("##Petbuff_listview", buffState.ListView))
							{
								buffState.ListView = imgui_Checkbox_Get("##Petbuff_listview");
							}
							imgui_SameLine(0);
							imgui_Text("List View");

							if (buffState.ListView)
							{
								imgui_Separator();
								if (imgui_Checkbox("##petbuff_showprogressbars", buffState.ShowProgressBars))
								{
									buffState.ShowProgressBars = imgui_Checkbox_Get("##petbuff_showprogressbars");
								}
								imgui_SameLine(0);
								imgui_Text("Show Progress Bars");

							}

						}
					}

				}
				// Use List View if enabled, otherwise use icon grid
				if (buffState.ListView)
				{
					if (buffState.DeBuffInfo.Count > 0)
					{
						RenderBuffListView(buffState.DeBuffInfo, "E3HubPetDeBuffTableListView", buffState.IconSize, buffState.FadeRatio, buffState.FadeTimeInMS, buffState.NewBuffsTimeStamps, buffState.SelectedFont, buffState.ShowProgressBars, buffState.WindowAlpha, buffState.SelectedFontSize);

					}
					RenderBuffListView(buffState.BuffInfo, "E3HubPetBuffTableListView", buffState.IconSize, buffState.FadeRatio, buffState.FadeTimeInMS, buffState.NewBuffsTimeStamps, buffState.SelectedFont, buffState.ShowProgressBars, buffState.WindowAlpha, buffState.SelectedFontSize);
				}
				else
				{
					using (var igFont = IMGUI_Fonts.Aquire())
					{
						igFont.PushFont(buffState.SelectedFont);
						igFont.PushFontSize(buffState.SelectedFontSize);

						using (var table = ImGUITable.Aquire())
						{
							int tableFlags = (int)(ImGuiTableFlags.ImGuiTableFlags_SizingFixedFit |
												  ImGuiTableFlags.ImGuiTableFlags_BordersOuter
												  );

							if (table.BeginTable("E3HubPetBuffTableSimple", 1, tableFlags, 0f, 0))
							{
								imgui_TableSetupColumn_Default("Buffs");
								List<TableRow_BuffInfo> currentStats = buffState.BuffInfo;
								Int32 counter = 0;
								foreach (var stats in currentStats)
								{
									if (counter % numberOfBuffsPerRow == 0)
									{
										imgui_TableNextRow();
										imgui_TableNextColumn();
									}
									else
									{
										imgui_SameLine(0, 0);
									}
									float x = imgui_GetCursorScreenPosX();
									float y = imgui_GetCursorScreenPosY();
									if (stats.Duration <= 12000 && stats.Duration >= 0) //if not a song
									{
										Int64 timeDelta = Core.StopWatch.ElapsedMilliseconds % 12000;
										long alpha = (Int64)(timeDelta * buffState.FadeRatio);

										imgui_GetWindowDrawList_AddRectFilled(x, y, x + buffState.IconSize, y + buffState.IconSize, GetColor(255, 0, 0, 255 - (uint)alpha));
										imgui_DrawSpellIconByIconIndex(stats.iconID, buffState.IconSize);
									}
									else
									{
										imgui_DrawSpellIconByIconIndex(stats.iconID, buffState.IconSize);

										if (buffState.NewBuffsTimeStamps.TryGetValue(stats.SpellID, out var ts))
										{
											Int64 timeDelta = Core.StopWatch.ElapsedMilliseconds - ts;

											long alpha = (Int64)(timeDelta * buffState.FadeRatio);

											if (alpha > 255) alpha = 255;
											imgui_GetWindowDrawList_AddRectFilled(x, y, x + buffState.IconSize, y + buffState.IconSize, GetColor(0, 255, 0, 255 - (uint)alpha));

											if (timeDelta > buffState.FadeTimeInMS) buffState.NewBuffsTimeStamps.Remove(stats.SpellID);

										}

									}
									using (var popup = ImGUIPopUpContext.Aquire())
									{
										if (popup.BeginPopupContextItemPerf("HC_RenderPetBuffTableSimpleIconContext", "PetBuffTableIconContext-", counter, ImGuiPopupFlags.MouseButtonRight))
										{
											using (var style = PushStyle.Aquire())
											{
												style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
												imgui_Text(stats.Name);
												imgui_Separator();
												if (imgui_MenuItem("Drop Pet Buff"))
												{
													string command = $"/removepetbuff {stats.Name}";
													if (!String.IsNullOrWhiteSpace(hubState.SelectedToonForBuffs))
													{
														E3.Bots.BroadcastCommandToPerson(hubState.SelectedToonForBuffs, command);
													}
													else
													{
														E3ImGUI.MQCommandQueue.Enqueue(command);
													}
												}
												if (imgui_MenuItem("Drop Pet buff from group pets"))
												{

													string command = $"/removepetbuff {stats.Name}";

													E3ImGUI.MQCommandQueue.Enqueue(command);
													E3.Bots.BroadcastCommandToGroup(command);
												}
												if (imgui_MenuItem("Drop pet buff from everyone's pet"))
												{
													string command = $"/removepetbuff {stats.Name}";
													E3ImGUI.MQCommandQueue.Enqueue(command);
													E3.Bots.BroadcastCommand(command);
												}
											}

										}
									}
									if (stats.SpellType == 0)
									{
										imgui_GetWindowDrawList_AddRectFilled(x, y, x + buffState.IconSize, y + buffState.IconSize, GetColor(255, 0, 0, 125));
									}
									if (!String.IsNullOrWhiteSpace(stats.SimpleDuration))
									{
										float newX = x + (float)(buffState.IconSize / 2) - (buffState.SelectedFontSize / 2);
										float newY = y + (float)((buffState.IconSize) - (buffState.SelectedFontSize));
										imgui_GetWindowDrawList_AddRectFilled(newX, newY, newX + (buffState.SelectedFontSize), newY + (buffState.IconSize - (newY - y)), GetColor(0, 0, 0, 100));
										imgui_GetWindowDrawList_AddText(newX, newY, GetColor(255, 255, 255, 255), stats.SimpleDuration);

									}

									if (!String.IsNullOrWhiteSpace(stats.HitCount))
									{
										imgui_GetWindowDrawList_AddText(x, y, GetColor(255, 255, 255, 255), stats.HitCount);

									}
									if (imgui_IsItemClicked((int)ImGuiMouseButton.Left) && stats.Spell != null)
									{
										var si_state = _state.GetState<State_SpellInfoWindow>();
										si_state.SpellInfo_Show = true;
										si_state.SpellInfo_Data = stats.Spell;
									}
									if (imgui_IsItemHovered())
									{
										using (var tooltip = ImGUIToolTip.Aquire())
										{
											imgui_Text($"Spell: {stats.Name}");
											imgui_Text($"SpellID: {stats.SpellID}");
											imgui_Text($"Duration: {stats.HoverOver_Display_Duration}");

											if (stats.Spell != null && stats.Spell.SpellEffects.Count > 0)
											{
												imgui_Separator();
												foreach (var effect in stats.Spell.SpellEffects)
												{
													if (!string.IsNullOrWhiteSpace(effect))
													{
														imgui_Text(effect);

													}
												}

											}

										}
									}
									counter++;
								}
							}
						}
					}
				}
			}

		}

	}
}
