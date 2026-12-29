using CommunityToolkit.HighPerformance.Buffers;
using E3Core.Processors;
using E3Core.Utility;
using MonoCore;
using System;
using System.Collections.Generic;
using static MonoCore.E3ImGUI;

namespace E3Core.UI.Windows.Hud
{
	public static partial class HudHubWindow
	{
		private static void RenderSongWindow()
		{
			var state = _state.GetState<State_SongWindow>();
			RenderHudWindow(state, state.WindowAlpha, state.Locked, RefreshBuffInfo, RenderSongTableSimple, 20, 540, 400, 150);
		}
		private static void RenderSongTableSimple()
		{
			var hubState = _state.GetState<State_PartyWindow>();
			var state = _state.GetState<State_SongWindow>();
			var buffState = _state.GetState<State_BuffWindow>();
			float widthAvail = imgui_GetContentRegionAvailX();

			Int32 numberOfBuffsPerRow = (int)widthAvail / state.IconSize;

			if (numberOfBuffsPerRow < 1) numberOfBuffsPerRow = 1;


			string songDisplay = String.Empty;
			Int32 keyCount = state.SongInfo.Count;
			ValueStringBuilder sb = new ValueStringBuilder(64);
			try
			{
				sb.Append("Songs: (");
				sb.Append(e3util.GetIntStr(keyCount));
				sb.Append(")");
				songDisplay = StringPool.Shared.GetOrAdd(sb.AsSpan());
			}
			finally
			{
				sb.Dispose();
			}
			using (var font = IMGUI_Fonts.Aquire())
			{
				font.PushFont(state.SelectedFont);
				font.PushFontSize(state.SelectedFontSize);
				imgui_Text(songDisplay);
			}
			{
				imgui_SameLine(0);
				float windowWidth = imgui_GetWindowWidth();
				imgui_SameLine(0);
				float availSpace = imgui_GetContentRegionAvailX();
				float buttonWidth = 40;
				float alignX = imgui_GetCursorPosX() + availSpace - buttonWidth;
				imgui_SetCursorPosX(alignX);

				if (imgui_InvisibleButton("##SongInfoSettingsInvisButton", buttonWidth, 20, (int)ImGuiMouseButton.Right | (int)ImGuiMouseButton.Left))
				{
				}
				using (var popup = ImGUIPopUpContext.Aquire())
				{
					if (popup.BeginPopupContextItem("##SongWindowSettingsPopup", ImGuiPopupFlags.MouseButtonRight))
					{
						RenderHudWindow_CommonMenuItems(state);

						using (var style = PushStyle.Aquire())
						{
							style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
							if (state.Locked)
							{
								if (imgui_MenuItem("UnLock"))
								{
									state.Locked = false;
								}
							}
							else
							{
								if (imgui_MenuItem("Lock"))
								{
									state.Locked = true;
								}
							}
						}

						imgui_Separator();
						using (var style = PushStyle.Aquire())
						{
							style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
							imgui_Text("Alpha");
						}


						string keyForInput = "##songWindow_alpha_set";
						imgui_SetNextItemWidth(100);
						if (imgui_InputInt(keyForInput, (int)(state.WindowAlpha * 255), 1, 20))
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
							state.WindowAlpha = ((float)updated) / 255f;
						}
						imgui_Separator();
						using (var style = PushStyle.Aquire())
						{
							style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
							imgui_Text("Icon Size");

						}
						imgui_SetNextItemWidth(100);
						if (imgui_InputInt("##SongWindow_icon_set", state.IconSize, 1, 20))
						{
							int updated = imgui_InputInt_Get("##SongWindow_icon_set");

							if (updated > 100)
							{
								updated = 100;

							}
							if (updated < 25)
							{
								updated = 25;

							}
							state.IconSize = updated;
						}

						imgui_Separator();
						using (var style = PushStyle.Aquire())
						{
							style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
							imgui_Text("Font");
						}


						using (var combo = ImGUICombo.Aquire())
						{
							if (combo.BeginCombo("##Select Font for SongBuffWindow", state.SelectedFont))
							{
								foreach (var pair in E3ImGUI.FontList)
								{
									bool sel = string.Equals(state.SelectedFont, pair.Key, StringComparison.OrdinalIgnoreCase);

									if (imgui_Selectable($"{pair.Key}", sel))
									{
										state.SelectedFont = pair.Key;
									}
								}
							}
						}
						using (var style = PushStyle.Aquire())
						{
							style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
							imgui_Text("Font Size");

						}
						imgui_SetNextItemWidth(100);
						keyForInput = "##songWindow_fontsize_set";
						if (imgui_InputInt(keyForInput, state.SelectedFontSize, 1, 20))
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
							state.SelectedFontSize = updated;
							imgui_InputInt_Clear(keyForInput);
						}

						imgui_Separator();
						using (var style = PushStyle.Aquire())
						{
							style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
							imgui_Text("View Mode");
						}

						if (imgui_Checkbox("##song_listview", state.ListView))
						{
							state.ListView = imgui_Checkbox_Get("##song_listview");
						}
						imgui_SameLine(0);
						imgui_Text("List View");

						if (state.ListView)
						{
							imgui_Separator();
							if (imgui_Checkbox("##song_showprogressbars", state.ShowProgressBars))
							{
								state.ShowProgressBars = imgui_Checkbox_Get("##song_showprogressbars");
							}
							imgui_SameLine(0);
							imgui_Text("Show Progress Bars");


						}

					}
				}
			}

			// Use List View if enabled, otherwise use icon grid
			if (state.ListView)
			{
				RenderBuffListView(state.SongInfo, "E3HubSongTableListView", state.IconSize, state.FadeRatio, state.FadeTimeInMS, buffState.NewBuffsTimeStamps, state.SelectedFont, state.ShowProgressBars, state.WindowAlpha, state.SelectedFontSize);
			}
			else
			{
				using (var igFont = IMGUI_Fonts.Aquire())
				{
					igFont.PushFont(state.SelectedFont);
					igFont.PushFontSize(state.SelectedFontSize);


					using (var table = ImGUITable.Aquire())
					{
						int tableFlags = (int)(ImGuiTableFlags.ImGuiTableFlags_SizingFixedFit |
											  ImGuiTableFlags.ImGuiTableFlags_BordersOuter
											  );

						if (table.BeginTable("E3HubSongTableSimple", 1, tableFlags, 0f, 0))
						{
							imgui_TableSetupColumn_Default("Songs");
							List<TableRow_BuffInfo> currentStats = state.SongInfo;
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

								///BLINKING THAT ITS GOING TO DROP OFF
								//bool show_alternate = true;//(int)(((float)Core.StopWatch.ElapsedMilliseconds / 1000f) * 1.0f) % 2 == 0;
								//if (stats.Duration <= 12000) //if not a song
								//{
								//	Int64 timeDelta = Core.StopWatch.ElapsedMilliseconds % 12000;
								//	long alpha = (Int64)(timeDelta * state.FadeRatio);

								//	imgui_GetWindowDrawList_AddRectFilled(x, y, x + state.IconSize, y + state.IconSize, GetColor(255, 0, 0, 255 - (uint)alpha));
								//	imgui_DrawSpellIconByIconIndex(stats.iconID, state.IconSize);
								//}
								//else
								//{
								imgui_DrawSpellIconByIconIndex(stats.iconID, state.IconSize);

								if (buffState.NewBuffsTimeStamps.TryGetValue(stats.SpellID, out var ts))
								{
									Int64 timeDelta = Core.StopWatch.ElapsedMilliseconds - ts;

									long alpha = (Int64)(timeDelta * state.FadeRatio);

									if (alpha > 255) alpha = 255;
									imgui_GetWindowDrawList_AddRectFilled(x, y, x + state.IconSize, y + state.IconSize, GetColor(0, 255, 0, 255 - (uint)alpha));

									if (timeDelta > state.FadeTimeInMS) buffState.NewBuffsTimeStamps.Remove(stats.SpellID);

								}
								//}


								using (var popup = ImGUIPopUpContext.Aquire())
								{
									if (popup.BeginPopupContextItemPerf("HC_RenderSongTableSimpleIconContext", "SongTableIconContext-", counter, ImGuiPopupFlags.MouseButtonRight))
									{
										using (var style = PushStyle.Aquire())
										{
											style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
											imgui_Text(stats.Name);
											imgui_Separator();
											if (imgui_MenuItem("Drop Song"))
											{
												string command = $"/removebuff {stats.Name}";
												if (!String.IsNullOrWhiteSpace(hubState.SelectedToonForBuffs))
												{
													E3.Bots.BroadcastCommandToPerson(hubState.SelectedToonForBuffs, command);
												}
												else
												{
													E3ImGUI.MQCommandQueue.Enqueue(command);
												}
											}
											if (imgui_MenuItem("Drop Song from group"))
											{

												string command = $"/removebuff {stats.Name}";

												E3ImGUI.MQCommandQueue.Enqueue(command);
												E3.Bots.BroadcastCommandToGroup(command);
											}
											if (imgui_MenuItem("Drop Song from everyone"))
											{
												string command = $"/removebuff {stats.Name}";
												E3ImGUI.MQCommandQueue.Enqueue(command);
												E3.Bots.BroadcastCommand(command);
											}
										}

									}
								}
								if (stats.SpellType == 0)
								{
									imgui_GetWindowDrawList_AddRectFilled(x, y, x + state.IconSize, y + state.IconSize, GetColor(255, 0, 0, 125));
								}
								if (!String.IsNullOrWhiteSpace(stats.SimpleDuration))
								{
									float newX = x + (float)(state.IconSize / 2) - (state.SelectedFontSize / 2);
									float newY = y + (float)((state.IconSize) - (state.SelectedFontSize));
									imgui_GetWindowDrawList_AddRectFilled(newX, newY, newX + (state.SelectedFontSize), newY + (state.IconSize - (newY - y)), GetColor(0, 0, 0, 100));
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
