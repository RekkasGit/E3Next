using CommunityToolkit.HighPerformance.Buffers;
using E3Core.Data;
using E3Core.Processors;
using E3Core.Utility;
using MonoCore;
using System;
using System.Runtime.InteropServices;
using static MonoCore.E3ImGUI;

namespace E3Core.UI.Windows.Hud
{
	public static partial class HudHubWindow
	{
		public static void RefreshXTargetInfo()
		{
			var buffState = _state.GetState<State_XTargetWindow>();

			if (!e3util.ShouldCheck(ref buffState.LastUpdated, buffState.LastUpdateInterval)) return;

			unsafe
			{
				int length;
				byte* p;
				p = MQ.GetXtargetDataPtr(out length);
				ReadOnlySpan<byte> data = new ReadOnlySpan<byte>(p, length);
				Int32 slotNumber = 1;
				while (data.Length > 0)
				{
					XTargetTypes targetTypes = (XTargetTypes)MemoryMarshal.Read<Int32>(data);
					data = data.Slice(4);

					Int32 mobId = MemoryMarshal.Read<Int32>(data);
					data = data.Slice(4);
					Int32 aggroPct = MemoryMarshal.Read<Int32>(data);
					data = data.Slice(4);
					Int32 pctHPs = MemoryMarshal.Read<Int32>(data);
					data = data.Slice(4);
					var slotData = buffState.XTargetInfo[slotNumber - 1];
					if (mobId > 0)
					{
						Spawn s;
						//remember to not force an update, only check what is in cache
						if (_spawns.TryByID(mobId, out s, false, true))
						{
							if (s.Dead)
							{
								slotData.Reset();
							}
							else
							{
								slotData.NPCID = mobId;
								slotData.Level = s.Level;
								slotData.CleanName = $"{s.CleanName} - ({s.PctHps}%)";
								slotData.ShortClassName = s.ClassShortName;
								slotData.PctHPs = pctHPs;
								slotData.PctAggro = aggroPct;
								slotData.Distance = (int)s.Distance3D;
								slotData.DistanceColor = GetDistanceSeverityColor(s.Distance3D);
								slotData.NPCConColor = GetConColorRGB(s.ConColorID);
								slotData.AggroColor = GetAggroSeverityColor(aggroPct);
							}
						}
						else
						{
							slotData.Reset();
						}
					}
					else
					{
						slotData.Reset();
					}
					slotNumber++;
				}
			}
		}
		private static void RenderXTargetInfo()
		{
			var state = _state.GetState<State_XTargetWindow>();
			if (state.Show)
			{
				HudIdleFade.RefreshConditions();
				RefreshXTargetInfo();

				var fade = HudIdleFade.For(state.WindowName);
				using (fade.Begin(state.UseIdleFade, state.GetIdleChangeKey()))
				using (var window = ImGUIWindow.Aquire())
				{
					imgui_SetNextWindowBgAlpha(state.WindowAlpha * fade.Opacity);
					
					// No scroll bar; the mouse wheel still scrolls the list when it is longer than the window.
					int flags = (int)ImGuiWindowFlags.ImGuiWindowFlags_NoTitleBar | (int)ImGuiWindowFlags.ImGuiWindowFlags_NoScrollbar;
					if (state.Locked)
					{
						flags = flags | (int)ImGuiWindowFlags.ImGuiWindowFlags_NoMove;
					}
					//imgui_SetNextWindowSizeConstraints(300, 250, 500, 400);
					if (window.Begin(state.WindowName, flags))
					{
						fade.CheckHover();
						if (state.IsDirty)
						{
							if (imgui_Button("Save"))
							{
								E3.CharacterSettings.SaveData();
								state.IsDirty = false;
							}
						}
						RenderXTargetInfo_Table();
						
					}
				}
			}

		}
		private static void RenderXTargetInfo_Table()
		{
			var hubState = _state.GetState<State_PartyWindow>();
			int tableFlags = (int)(ImGuiTableFlags.ImGuiTableFlags_Borders | ImGuiTableFlags.ImGuiTableFlags_SizingStretchProp | ImGuiTableFlags.ImGuiTableFlags_Resizable | ImGuiTableFlags.ImGuiTableFlags_Reorderable);
			var state = _state.GetState<State_XTargetWindow>();



			imgui_SameLine(0);
			float windowWidth = imgui_GetWindowWidth();
			imgui_SameLine(0);
			float availSpace = imgui_GetContentRegionAvailX();
			float buttonWidth = 40;
			float alignX = imgui_GetCursorPosX() + availSpace - buttonWidth;
			imgui_SetCursorPosX(alignX);

			//first we create the invis button for right click options
			if (imgui_InvisibleButton("##XTargetInfoSettingsInvisButton", buttonWidth, 10, (int)ImGuiMouseButton.Right | (int)ImGuiMouseButton.Left))
			{
			}
			//right click options
			using (var popup = ImGUIPopUpContext.Aquire())
			{
				if (popup.BeginPopupContextItem("##XTargetWindowSettingsPopup", ImGuiPopupFlags.MouseButtonRight))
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
					string keyForInput = "##XTargetWindow_alpha_set";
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
						imgui_Text("Font");
					}


					using (var combo = ImGUICombo.Aquire())
					{
						if (combo.BeginCombo("##Select Font for XTargetBuffWindow", state.SelectedFont))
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
					keyForInput = "##XTargetWindow_fontsize_set";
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
					imgui_Text("Name color picker");
					imgui_SetNextItemWidth(150.0f);
					if (imgui_ColorPicker4_Float("##XTargetListView_NameColorPicker", state.RGBA_ListView_NameColor[0], state.RGBA_ListView_NameColor[1], state.RGBA_ListView_NameColor[2], state.RGBA_ListView_NameColor[3], 0))
					{
						float[] newColors = imgui_ColorPicker_GetRGBA_Float("##XTargetListView_NameColorPicker");
						state.RGBA_ListView_NameColor[0] = newColors[0];
						state.RGBA_ListView_NameColor[1] = newColors[1];
						state.RGBA_ListView_NameColor[2] = newColors[2];
						state.RGBA_ListView_NameColor[3] = newColors[3];
						state.IsDirty = true;

					}

					imgui_Separator();
					imgui_Text("Progress color picker");
					imgui_SetNextItemWidth(150.0f);
					if (imgui_ColorPicker4_Float("##XTargetListView_ProgressColorPicker", state.RGBA_ListView_ProgressBarColor[0], state.RGBA_ListView_ProgressBarColor[1], state.RGBA_ListView_ProgressBarColor[2], state.RGBA_ListView_ProgressBarColor[3], 0))
					{
						float[] newColors = imgui_ColorPicker_GetRGBA_Float("##XTargetListView_ProgressColorPicker");
						state.RGBA_ListView_ProgressBarColor[0] = newColors[0];
						state.RGBA_ListView_ProgressBarColor[1] = newColors[1];
						state.RGBA_ListView_ProgressBarColor[2] = newColors[2];
						state.RGBA_ListView_ProgressBarColor[3] = newColors[3];
						state.IsDirty = true;


					}
				}
			}

			//RenderBuffListView(state.SongInfo, "E3HubSongTableListView", state.IconSize, state.FadeRatio, state.FadeTimeInMS, buffState.NewBuffsTimeStamps, state.SelectedFont, state.ShowProgressBars, state.WindowAlpha, state.SelectedFontSize);

			string tableName = "E3HubXTargetTableListView";


			using (var font = IMGUI_Fonts.Aquire())
			{
				font.PushFont(state.SelectedFont);
				font.PushFontSize(state.SelectedFontSize);
				//remove padding between rows
				using (var stylevar = PushStyle.Aquire())
				{
					//stylevar.PushStyleVarVec2((int)ImGuiStyleVar.CellPadding, 5, 5);
					using (var table = ImGUITable.Aquire())
					{
						
						if (table.BeginTable(tableName,6, tableFlags, 0f, 0))
						{
							imgui_TableSetupColumn("Dist",(int)ImGuiTableColumnFlags.ImGuiTableColumnFlags_WidthFixed,0);
							imgui_TableSetupColumn("ID", (int)ImGuiTableColumnFlags.ImGuiTableColumnFlags_WidthFixed, 0);
							imgui_TableSetupColumn("Level", (int)ImGuiTableColumnFlags.ImGuiTableColumnFlags_WidthFixed, 0);
							imgui_TableSetupColumn("Class", (int)ImGuiTableColumnFlags.ImGuiTableColumnFlags_WidthFixed, 0);
							imgui_TableSetupColumn("Aggro", (int)ImGuiTableColumnFlags.ImGuiTableColumnFlags_WidthFixed, 0);
							imgui_TableSetupColumn("Name", (int)ImGuiTableColumnFlags.ImGuiTableColumnFlags_WidthStretch, 0);
							imgui_TableHeadersRow();

							using (var igFont = IMGUI_Fonts.Aquire())
							{
								igFont.PushFont(state.SelectedFont);
								igFont.PushFontSize(state.SelectedFontSize);
								foreach (var stats in state.XTargetInfo)
								{

									imgui_TableNextRow();
									
									if(stats.NPCID>0)
									{
										imgui_TableSetColumnIndex(0);
										var dc = stats.DistanceColor;
										imgui_TextColored(dc.r, dc.g, dc.b, 1.0f, e3util.GetIntStr(stats.Distance));
										
										imgui_TableSetColumnIndex(1);
										imgui_Text(e3util.GetIntStr(stats.NPCID));
										imgui_TableSetColumnIndex(2);
										var cc = stats.NPCConColor;
										imgui_TextColored(cc.r, cc.g, cc.b, 1.0f, e3util.GetIntStr(stats.Level));
										imgui_TableSetColumnIndex(3);
										imgui_Text(stats.ShortClassName);
										imgui_TableSetColumnIndex(4);
										var ac = stats.AggroColor;
										imgui_TextColored(ac.r,ac.g,ac.b,1.0f,e3util.GetIntStr(stats.PctAggro));
										imgui_TableSetColumnIndex(5);

									}
									else
									{
										imgui_TableSetColumnIndex(0);
										imgui_Text(String.Empty);
										imgui_TableSetColumnIndex(1);
										imgui_Text(String.Empty);
										imgui_TableSetColumnIndex(2);
										imgui_Text(String.Empty);
										imgui_TableSetColumnIndex(3);
										imgui_Text(String.Empty);
										imgui_TableSetColumnIndex(4);
										imgui_Text(String.Empty);
										imgui_TableSetColumnIndex(5);
									}

									int smallIconSize = state.SelectedFontSize;
									//imgui_DrawSpellIconByIconIndex(stats.iconID, smallIconSize);
									//imgui_TableSetColumnIndex(1);

									// Yellow text for buffs expiring soon (< 5 minutes)

									float textPosX, textPosY;


									if (stats.NPCID > 0)
									{
										using (var style = PushStyle.Aquire())
										{
											bool show_alternate = (int)(((float)Core.StopWatch.ElapsedMilliseconds / 1000f) * 1.0f) % 2 == 0;
											//if (stats.Duration < 30000 && stats.Duration > -1 && show_alternate && stats.BuffType != 1) //if not a song
											//{
											//	style.PushStyleColor((int)ImGuiCol.FrameBg, state.RGBA_ListView_ProgressBarBlinkColor[0], state.RGBA_ListView_ProgressBarBlinkColor[0], state.RGBA_ListView_ProgressBarBlinkColor[0], windowAlpha);
											//}
											//else
											{
												style.PushStyleColor((int)ImGuiCol.FrameBg, state.XTargetListView_ProgressBGColor[0], state.XTargetListView_ProgressBGColor[1], state.XTargetListView_ProgressBGColor[2], state.WindowAlpha);


											}
											//style.PushStyleColor((int)ImGuiCol.PlotHistogram, state.RGBA_ListView_ProgressBarColor[0], state.RGBA_ListView_ProgressBarColor[1], state.RGBA_ListView_ProgressBarColor[2], state.RGBA_ListView_ProgressBarColor[3]);



											float widthOfColumn = imgui_GetContentRegionAvailX();
											float progress = (float)stats.PctHPs / (float)100;
											uint colorStart = GetColor(state.RGBA_ListView_ProgressBarColor[0], state.RGBA_ListView_ProgressBarColor[1], state.RGBA_ListView_ProgressBarColor[2], state.RGBA_ListView_ProgressBarColor[3]);
											uint colorEnd = GetColor(state.RGBA_ListView_ProgressBarColor[0], state.RGBA_ListView_ProgressBarColor[1], state.RGBA_ListView_ProgressBarColor[2], state.RGBA_ListView_ProgressBarColor[3]);


											float textHeight = imgui_GetTextLineHeight();

											ProgressBarGradient(progress, widthOfColumn, (float)textHeight, colorStart, colorEnd, false);
											//imgui_ProgressBar(((float)stats.Duration / (float)stats.MaxDuration_Value), selectedFontSize, widthOfColumn, "");
										}

										float[] barPos = imgui_GetItemRectMin();
										float[] barSize = imgui_GetItemRectSize();

										//this centers the text
										//float textPosX = barPos[0] + (barSize[0] - textSize[0]) * 0.5f;
										textPosX = barPos[0];
										textPosY = barPos[1] + (barSize[1] - state.SelectedFontSize) * 0.5f;

										imgui_GetWindowDrawList_AddText(textPosX, textPosY, GetColor(state.RGBA_ListView_NameColor[0], state.RGBA_ListView_NameColor[1], state.RGBA_ListView_NameColor[2], state.RGBA_ListView_NameColor[3]), stats.CleanName);
										//float textStop = imgui_CalcTextSizeX(stats.CleanName);
										//imgui_GetWindowDrawList_AddText(textPosX + textStop, textPosY, GetColor(state.RGBA_ListView_NameColor[0], state.RGBA_ListView_NameColor[1], state.RGBA_ListView_NameColor[2], state.RGBA_ListView_NameColor[3]), "Testing more text");
										imgui_SameLine(0, 4);
									}
									
									bool selected = false;
									string selectableKey = String.Empty;
									ValueStringBuilder sb = new ValueStringBuilder(64);
									try
									{
										sb.Append("##XTarget_TargetNPC_");
										sb.Append(e3util.GetIntStr(stats.SlotID));
										selectableKey = StringPool.Shared.GetOrAdd(sb.AsSpan());
									}
									finally
									{
										sb.Dispose();
									}

									if (imgui_Selectable_WithFlags(selectableKey, selected, (int)ImGuiSelectableFlags.ImGuiSelectableFlags_SpanAllColumns|(int)ImGuiSelectableFlags.ImGuiSelectableFlags_AllowDoubleClick))
									{
										// Left-click command
										
										if(stats.NPCID>0)
										{
											if (imgui_IsMouseDoubleClicked(0))
											{

												if(!string.IsNullOrWhiteSpace(state.XTargetDoubleClickOverrideCommand))
												{
													
													string command = state.XTargetDoubleClickOverrideCommand;
													if(command.Contains("${slot}"))
													{
														command=command.Replace("${slot}", stats.SlotID.ToString());
													}
													if (command.Contains("${npcid}"))
													{
														command = command.Replace("${npcid}", stats.NPCID.ToString());
													}
													if (String.IsNullOrEmpty(state.XTargetDoubleClickOverrideFlags))
													{
												
														E3ImGUI.MQCommandQueue.Enqueue($"{command}");
													}
													else
													{
														E3ImGUI.MQCommandQueue.Enqueue($"{command} {state.XTargetDoubleClickOverrideFlags}");
													}
												}
												else
												{
													if (String.IsNullOrEmpty(state.XTargetDoubleClickOverrideFlags))
													{
														E3ImGUI.MQCommandQueue.Enqueue($"/assistme {stats.NPCID}");
													}
													else
													{

														string flags = state.XTargetDoubleClickOverrideFlags;
														if (flags.Contains("${slot}"))
														{
															flags=flags.Replace("${slot}", stats.SlotID.ToString());
														}
														if (flags.Contains("${npcid}"))
														{
															flags = flags.Replace("${npcid}", stats.NPCID.ToString());
														}
														E3ImGUI.MQCommandQueue.Enqueue($"/assistme {stats.NPCID} {state.XTargetDoubleClickOverrideFlags}");
													}

												}

											}
											else
											{
												
												string command = $"/target id {stats.NPCID}";
												E3ImGUI.MQCommandQueue.Enqueue(command);
												
											}

										}
									}

									// Right-click context menu
									using (var popup = ImGUIPopUpContext.Aquire())
									{
										selectableKey = String.Empty;

										//get the hash of the table name and store it in the
										//upper parts of the int64, and put the spell id in the lower parts
										int tableHash = tableName.GetHashCode();
										Int64 keyToUse = (long)tableHash << 32;
										keyToUse |= (Int64)(uint)stats.NPCID;
										sb = new ValueStringBuilder(128);
										try
										{
											sb.Append(tableName);
											sb.Append("_Context_");
											sb.Append(e3util.GetIntStr(stats.SlotID));
											selectableKey = StringPool.Shared.GetOrAdd(sb.AsSpan());
										}
										finally
										{
											sb.Dispose();
										}
										if (popup.BeginPopupContextItem(selectableKey, ImGuiPopupFlags.MouseButtonRight))
										{
											using (var style = PushStyle.Aquire())
											{
												style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
												imgui_Text(stats.CleanName);
												imgui_Separator();
												if (imgui_MenuItem("Target NPC"))
												{
													string command = $"/target id {stats.NPCID}";
													E3ImGUI.MQCommandQueue.Enqueue(command);
												}
												if (imgui_MenuItem("Set current target to slot"))
												{
													var targetstate = _state.GetState<State_TargetInfoWindow>();
													
													if (targetstate.HasTarget)
													{
															E3ImGUI.MQCommandQueue.Enqueue($"/xtarget set {stats.SlotID} \"{targetstate.TargetRawName}\"");
													}
												}
												if (imgui_MenuItem("Set to Auto Hater"))
												{
													E3ImGUI.MQCommandQueue.Enqueue($"/xtarget set {stats.SlotID} autohater");
												}
												imgui_Separator();
												if (imgui_MenuItem("Assist"))
												{
													E3ImGUI.MQCommandQueue.Enqueue($"/assistme {stats.NPCID}");
												}
												if (imgui_MenuItem("Assist (not me)"))
												{
													E3ImGUI.MQCommandQueue.Enqueue($"/assistme {stats.NPCID} /ignoreme");
												}
												imgui_Separator();
												if (imgui_MenuItem("Assist /All"))
												{
													E3ImGUI.MQCommandQueue.Enqueue($"/assistme {stats.NPCID} /all");
												}
												if (imgui_MenuItem("Assist (not me) /All"))
												{
													E3ImGUI.MQCommandQueue.Enqueue($"/assistme {stats.NPCID} /ignoreme /all");
												}
											}

											
										}
									}
								}
							}
						}
					}
				}
			}

		}

	}
}
