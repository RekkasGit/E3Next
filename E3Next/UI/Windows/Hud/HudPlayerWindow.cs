using E3Core.Processors;
using E3Core.Utility;
using MonoCore;
using System;
using System.Collections.Generic;
using System.Linq;
using static MonoCore.E3ImGUI;

namespace E3Core.UI.Windows.Hud
{
	public static partial class HudHubWindow
	{
		private static void RenderPlayerWindow()
		{
			var state = _state.GetState<State_PlayerInfoWindow>();
			RenderHudWindow(state, state.WindowAlpha, state.Locked, RefreshPlayerInfo, RenderPlayerInfo, 430, 190, 300, 120);
		}
		private static void RefreshPlayerCast(State_PlayerInfoWindow state)
		{
			if (!state.ShowCastBar)
			{
				state.CastSpellID = 0;
				state.CastTotalMs = 0;
				return;
			}
			if (!e3util.ShouldCheck(ref state.CastLastUpdated, state.CastUpdateInterval)) return;

			Int32 spellID = MQ.Query<Int32>("${Me.Casting.ID}");
			if (spellID <= 0)
			{
				//no spell casting, put this window back to its defaults.
				WindowKeepMs[state.WindowName] = (int)Math.Min(state.CastUpdateInterval, state.PlayerInfoUpdateInterval);
				state.CastSpellID = 0;
				state.CastTotalMs = 0;
				return;
			}
			//start refreshing this window faster
			WindowKeepMs[state.WindowName]=20;
		
			Int64 now = Core.StopWatch.ElapsedMilliseconds;
			Int64 left = MQ.Query<Int32>("${Me.CastTimeLeft}");
			if (left < 0) left = 0;

			// A new cast: another spell, or the same spell again with more time left than the last one had.
			// The total comes from the first sighting, since MyCastTime does not include focus on every client.
			if (spellID != state.CastSpellID || left > (state.CastEndTimeStamp - now) + 250)
			{
				state.CastSpellID = spellID;
				state.CastTotalMs = left;
			}
			state.CastEndTimeStamp = now + left;
		}
		private static void RefreshPlayerInfo()
		{
			try
			{
				var state = _state.GetState<State_PlayerInfoWindow>();
				RefreshPlayerCast(state);
				if (!e3util.ShouldCheck(ref state.PlayerInfoLastUpdated, state.PlayerInfoUpdateInterval)) return;

				state.PlayerLevel = MQ.Query<int>("${Me.Level}");
				state.PlayerHPPercent = E3.PctHPs;
				state.PlayerManaPercent = MQ.Query<int>("${Me.PctMana}");
				state.PlayerEndPercent = MQ.Query<int>("${Me.PctEndurance}");
				state.PlayerExp = MQ.Query<Decimal>("${Me.PctExp}");
				state.PlayerAAPoints = MQ.Query<int>("${Me.AAPoints}");
				state.PlayerHPCurrent = MQ.Query<int>("${Me.CurrentHPs}");
				state.PlayerHPMax = MQ.Query<int>("${Me.MaxHPs}");
				state.PlayerManaCurrent = MQ.Query<int>("${Me.CurrentMana}");
				state.PlayerManaMax = MQ.Query<int>("${Me.MaxMana}");
				state.PlayerEndCurrent = MQ.Query<int>("${Me.CurrentEndurance}");
				state.PlayerEndMax = MQ.Query<int>("${Me.MaxEndurance}");
				state.InCombat = MQ.Query<bool>("${Me.Combat}");


				state.PlayerHPColor = GetResourceSeverityColor(state.PlayerHPCurrent);
				state.PlayerManaColor = GetResourceSeverityColor(state.PlayerManaCurrent);
				state.PlayerEndColor = GetResourceSeverityColor(state.PlayerEndCurrent);



				if (String.IsNullOrEmpty(state.DisplayPlayerInfo) || state.DisplayPlayerInfo_Level != state.PlayerLevel)
				{
					state.DisplayPlayerInfo = $"{E3.CurrentName} - Lvl:{state.PlayerLevel}";
					state.DisplayPlayerInfo_Level = state.PlayerLevel;
				}


				if (state.ShowHPAsPercent)
				{
					state.DisplayHPCurrent = PercentString(state.PlayerHPPercent);
					state.DisplayHPMax = $"{state.PlayerHPMax:N0}";
				}
				else
				{
					state.DisplayHPCurrent = $"{state.PlayerHPCurrent:N0}";
					state.DisplayHPMax = $"{state.PlayerHPMax:N0}";
				}

				if (state.PlayerManaCurrent > 0)
				{
					if (state.ShowManaAsPercent)
					{
						state.DisplayManaCurrent = $"{state.PlayerManaPercent}%";
						state.DisplayManaMax = $"{state.PlayerManaMax:N0}";
					}
					else
					{
						state.DisplayManaCurrent = $"{state.PlayerManaCurrent:N0}";
						state.DisplayManaMax = $"{state.PlayerManaMax:N0}";
					}
				}
				if (state.ShowEndAsPercent)
				{
					state.DisplayEndCurrent = PercentString(state.PlayerEndPercent);
					state.DisplayEndMax = $"{state.PlayerEndMax:N0}";
				}
				else
				{
					state.DisplayEndCurrent = $"{state.PlayerEndCurrent:N0}";
					state.DisplayEndMax = $"{state.PlayerEndMax:N0}";
				}


				state.DisplayExp = $"{state.PlayerExp:F2}%";
				state.DisplayAA = $"({state.PlayerAAPoints})";

				string activeDisc = E3.Bots.Query<string>(E3.CurrentName, "${Me.ActiveDisc}");
				Int32 durationOfDiscInSeconds = E3.Bots.Query<Int32>(E3.CurrentName, "${Me.ActiveDiscTimeLeft}");

				if (!String.IsNullOrWhiteSpace(activeDisc))
				{
					state.ActiveDiscPercentLeft = MQ.Query<Decimal>("${Window[CombatAbilityWnd].Child[CAW_CombatEffectTimeRemainingGauge].Value}") / 10;
				}
				if (String.IsNullOrWhiteSpace(activeDisc))
				{
					state.PreviousDisc = string.Empty;
				}
				else
				{
					string PreviousDisc = state.PreviousDisc;
					if (PreviousDisc != activeDisc)
					{
						state.PreviousDisc = activeDisc;
						state.PreviousDiscTimeStamp = Core.StopWatch.ElapsedMilliseconds;
					}
				}
				state.ActiveDisc = activeDisc;
				if (!String.IsNullOrEmpty(state.PreviousDisc))
				{
					state.Display_ActiveDiscTimeleft = ((((durationOfDiscInSeconds * 1000) + state.PreviousDiscTimeStamp) - Core.StopWatch.ElapsedMilliseconds) / 1000).ToString() + "s";

				}
			}
			catch (Exception ex)
			{
				MQ.WriteDelayed($"Issue in RefreshPlayerInfo. Message:{ex.Message}  Stack:{ex.StackTrace}");
			}
		}

		private static void RefreshPeerAAInfo()
		{
			var state = _state.GetState<State_PeerAAWindow>();
			if (!state.Show) return;
			if (!e3util.ShouldCheck(ref state.LastUpdated, state.UpdateInterval)) return;

			var hubState = _state.GetState<State_PartyWindow>();
			state.PeerAAInfo.Clear();
			List<string> users = E3.Bots.BotsConnected().ToList();
			users.Sort();
			if (hubState.PeerSortOrder == "Me On Top" && users.Remove(E3.CurrentName))
			{
				users.Insert(0, E3.CurrentName);
			}
			foreach (var user in users)
			{
				string aaPoints = E3.Bots.Query<string>(user, "${Me.AAPoints}");
				state.PeerAAInfo.Add((user, aaPoints));
			}
		}
		private static void RenderPeerAAWindow()
		{
			var state = _state.GetState<State_PeerAAWindow>();
			RefreshPeerAAInfo();
			imgui_Text("Peer AA Points");
			imgui_Separator();

			using (var table = ImGUITable.Aquire())
			{
				int tableFlags = (int)(ImGuiTableFlags.ImGuiTableFlags_SizingStretchProp |
									  ImGuiTableFlags.ImGuiTableFlags_BordersInnerH |
									  ImGuiTableFlags.ImGuiTableFlags_RowBg);
				if (table.BeginTable("##PeerAATable", 2, tableFlags, 0f, 0))
				{
					imgui_TableSetupColumn_Default("Name");
					imgui_TableSetupColumn_Default("AA Points");
					imgui_TableHeadersRow();

					foreach (var peer in state.PeerAAInfo)
					{
						imgui_TableNextRow();
						imgui_TableSetColumnIndex(0);
						imgui_TextColored(0.275f, 0.860f, 0.85f, 1.0f, peer.Name);
						imgui_TableSetColumnIndex(1);
						imgui_TextColored(0.95f, 0.85f, 0.35f, 1.0f, peer.AAPoints);
					}
				}
			}
		}
		private static void RenderPlayerInfo()
		{
			var state = _state.GetState<State_PlayerInfoWindow>();

			using (var font = IMGUI_Fonts.Aquire())
			{
				font.PushFont(state.SelectedFont);
				font.PushFontSize(state.SelectedFontSize);
				if (state.PlayerLevel == 0) return;

				float pad = 4f;
				float underlayStartY = imgui_GetCursorScreenPosY();
				float underlayStartX = imgui_GetCursorPosX();
				float widthAvail = imgui_GetContentRegionAvailX();
				float borderX = imgui_GetWindowPosX() + pad;
				float borderW = imgui_GetWindowWidth() - (pad * 2);


				{
					imgui_TextColored(0.275f, 0.860f, 0.85f, 1.0f, state.DisplayPlayerInfo);
					if (state.PlayerExp <= 100m)
					{
						imgui_SameLine(0, 10);
						imgui_TextColored(0.95f, 0.70f, 0.50f, 1.0f, "XP:");
						imgui_SameLine(0, 0);
						imgui_TextColored(0.95f, 0.70f, 0.50f, 1.0f, state.DisplayExp);
					}
					imgui_SameLine(0, 10);
					using (var aaStyle = PushStyle.Aquire())
					{
						aaStyle.PushStyleColor((int)ImGuiCol.Button, 0f, 0f, 0f, 0f);
						aaStyle.PushStyleColor((int)ImGuiCol.ButtonHovered, 0.3f, 0.3f, 0.3f, 0.4f);
						aaStyle.PushStyleColor((int)ImGuiCol.ButtonActive, 0.2f, 0.2f, 0.2f, 0.4f);
						aaStyle.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
						aaStyle.PushStyleVarVec2((int)ImGuiStyleVar.FramePadding, 0, 0);
						var peerAAState = _state.GetState<State_PeerAAWindow>();
						if (imgui_Button("##PeerAAToggle"))
						{
							peerAAState.Show = !peerAAState.Show;
							imgui_Begin_OpenFlagSet(peerAAState.WindowName, peerAAState.Show);
						}
					}
					float windowWidth = imgui_GetWindowWidth();
					imgui_SameLine(0);
					float availSpace = imgui_GetContentRegionAvailX();
					if (imgui_InvisibleButton("##PlayerInfoSettingsInvisButton", availSpace, 20, (int)ImGuiMouseButton.Right | (int)ImGuiMouseButton.Left))
					{
					}
					using (var font2 = IMGUI_Fonts.Aquire())
					{
						font2.PushFont("robo");
						using (var popup = ImGUIPopUpContext.Aquire())
						{
							if (popup.BeginPopupContextItem("##PlayerInfoSettingsPopup", ImGuiPopupFlags.MouseButtonRight))
							{
								RenderHudWindow_CommonMenuItems(state);

								using (var style = PushStyle.Aquire())
								{
									style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
									if (state.Locked)
									{
										if (imgui_MenuItem("UnLock")) state.Locked = false;
									}
									else
									{
										if (imgui_MenuItem("Lock")) state.Locked = true;
									}
								}
								imgui_Separator();
								var peerAAState = _state.GetState<State_PeerAAWindow>();

								if (imgui_Checkbox("##show_peer_aa", peerAAState.Show))
								{
									ShowGenericWindow(peerAAState, imgui_Checkbox_Get("##show_peer_aa"));
								}
								imgui_SameLine(0);
								imgui_Text("Show Peer AA");
								imgui_Separator();
								using (var style = PushStyle.Aquire())
								{
									style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
									imgui_Text("Alpha");
								}
								imgui_Separator();
								string keyForInput = "##PlayerInfoWindow_alpha_set";
								imgui_SetNextItemWidth(100);
								if (imgui_InputInt(keyForInput, (int)(state.WindowAlpha * 255), 1, 20))
								{
									int updated = imgui_InputInt_Get(keyForInput);
									if (updated > 255) updated = 255;
									if (updated < 0) updated = 0;
									state.WindowAlpha = ((float)updated) / 255f;
								}
								using (var style = PushStyle.Aquire())
								{
									style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
									imgui_Text("Font");
								}


								using (var combo = ImGUICombo.Aquire())
								{
									if (combo.BeginCombo("##Select Font for Playerinfo", state.SelectedFont))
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
								imgui_Separator();
								keyForInput = "##Select FontSize for Playerinfo";
								using (var style = PushStyle.Aquire())
								{
									style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
									imgui_Text("Font Size");

								}
								imgui_SetNextItemWidth(100);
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
									imgui_Text("Display Mode");
								}
								if (imgui_Checkbox("##show_hp_as_pct", state.ShowHPAsPercent))
									state.ShowHPAsPercent = imgui_Checkbox_Get("##show_hp_as_pct");
								imgui_SameLine(0);
								imgui_Text("HP as %");

								if (imgui_Checkbox("##show_mana_as_pct", state.ShowManaAsPercent))
									state.ShowManaAsPercent = imgui_Checkbox_Get("##show_mana_as_pct");
								imgui_SameLine(0);
								imgui_Text("Mana as %");

								if (imgui_Checkbox("##show_end_as_pct", state.ShowEndAsPercent))
									state.ShowEndAsPercent = imgui_Checkbox_Get("##show_end_as_pct");
								imgui_SameLine(0);
								imgui_Text("End as %");

								if (imgui_Checkbox("##show_progress_bars", state.ShowProgressBars))
									state.ShowProgressBars = imgui_Checkbox_Get("##show_progress_bars");
								imgui_SameLine(0);
								imgui_Text("Progress Bars");

								RenderPlayerCastBarSettings(state, "##show_cast_bar", "##cast_bar_color");
							}
						}

					}
				}

				float wdithOfWindow = imgui_GetWindowWidth();

				if (!state.ShowProgressBars)
				{
					// Inline text mode: HP, MP, EN all on one line
					var hp = state.PlayerHPColor;
					imgui_Text("HP:");
					imgui_SameLine(0, 2);
					imgui_TextColored(hp.r, hp.g, hp.b, 1.0f, state.DisplayHPCurrent);
					if (!state.ShowHPAsPercent)
					{
						imgui_SameLine(0, 0); imgui_Text("/");
						imgui_SameLine(0, 0);
						imgui_TextColored(0, 1, 0, 1.0f, state.DisplayHPMax);
					}

					if (state.PlayerManaMax > 0)
					{
						var mana = state.PlayerManaColor;
						imgui_SameLine(0, 10);
						imgui_Text("MP:");
						imgui_SameLine(0, 2);
						imgui_TextColored(mana.r, mana.g, mana.b, 1.0f, state.DisplayManaCurrent);
						if (!state.ShowManaAsPercent)
						{
							imgui_SameLine(0, 0); imgui_Text("/");
							imgui_SameLine(0, 0);
							imgui_TextColored(0, 1, 0, 1.0f, state.DisplayManaMax);
						}
					}

					{
						var end = state.PlayerEndColor;
						imgui_SameLine(0, 10);
						imgui_Text("EN:");
						imgui_SameLine(0, 2);
						imgui_TextColored(end.r, end.g, end.b, 1.0f, state.DisplayEndCurrent);
						if (!state.ShowEndAsPercent)
						{
							imgui_SameLine(0, 0); imgui_Text("/");
							imgui_SameLine(0, 0);
							imgui_TextColored(0, 1, 0, 1.0f, state.DisplayEndMax);
						}
					}

					// Disc still uses progress bar
					if (!String.IsNullOrWhiteSpace(state.ActiveDisc))
					{
						using (var style = PushStyle.Aquire())
						{
							style.PushStyleColor((int)ImGuiCol.PlotHistogram, state.DiscProgressBarColor[0], state.DiscProgressBarColor[1], state.DiscProgressBarColor[2], state.DiscProgressBarColor[3]);
							imgui_TextColored(0.95f, 0.85f, 0.35f, 1.0f, state.ActiveDisc);
							using (var push = Push.Aquire())
							{
								push.PushItemWidth(-1);
								imgui_ProgressBar((((float)state.ActiveDiscPercentLeft) / (float)100), 0, 0, $"({state.Display_ActiveDiscTimeleft}) {e3util.GetDecimalString(state.ActiveDiscPercentLeft)}%");
							}
						}
					}
				}
				else
				{
					// Progress bar mode: use table layout
					using (var stylevar = PushStyle.Aquire())
					{

						List<string> columnSections = state.DefaultColumns;
						if (!String.IsNullOrWhiteSpace(state.ActiveDisc))
						{
							columnSections = state.DefaultColumnsWithDisc;
						}

						using (var table = ImGUITable.Aquire())
						{
							float sizeOfHPText = (imgui_CalcTextSizeX(state.DisplayHPMax) * 2) + imgui_CalcTextSizeX("HP:/");//bit more for disc information
							Int32 numOfColumns = (int)wdithOfWindow / (int)sizeOfHPText;

							if (numOfColumns < 1) numOfColumns = 1;
							if (numOfColumns > columnSections.Count) numOfColumns = columnSections.Count;

							int flags = (int)ImGuiTableFlags.ImGuiTableFlags_SizingFixedFit;


							table.BeginTable("PlayerInfoTable", numOfColumns, flags, 0, 0);

							for (Int32 i = 0; i < numOfColumns; i++)
							{
								imgui_TableSetupColumn("", (int)ImGuiTableColumnFlags.ImGuiTableColumnFlags_WidthFixed, sizeOfHPText + 15);
							}

							for (Int32 i = 0; i < columnSections.Count; i++)
							{
								if (i % numOfColumns == 0)
								{
									imgui_TableNextRow();
								}
								imgui_TableNextColumn();
								if (columnSections[i] == "hp")
								{
									var hp = state.PlayerHPColor;
									float startHPLocationX = imgui_GetCursorPosX();

									if (!state.ShowHPAsPercent)
									{
										imgui_Text("HP:");
										imgui_SameLine(0, 2);
										imgui_TextColored(hp.r, hp.g, hp.b, 1.0f, state.DisplayHPCurrent);
										imgui_SameLine(0, 0); imgui_Text("/");
										imgui_SameLine(0, 0);
										imgui_TextColored(0, 1, 0, 1.0f, state.DisplayHPMax);
									}

									float endHPLocationX = imgui_GetCursorPosX();
									using (var style = PushStyle.Aquire())
									{
										style.PushStyleColor((int)ImGuiCol.PlotHistogram, 1, 0, 0, 1); //red

										using (var push = Push.Aquire())
										{
											push.PushItemWidth(-1);

											uint colorStart = GetColor(100, 0, 0, 255);
											uint colorEnd = GetColor(255, 50, 50, 100);
											E3ImGUI.ProgressBarGradient((float)state.PlayerHPPercent / 100f, sizeOfHPText, 0, colorStart, colorEnd);

										}

									}
								}
								if (columnSections[i] == "resource")
								{

									if (state.PlayerManaMax > 0)
									{
										if (numOfColumns > 1)
										{

											//imgui_Text("");
											//imgui_SameLine(20);
										}
										var mana = state.PlayerManaColor;

										if (!state.ShowManaAsPercent)
										{
											imgui_Text("MP:");
											imgui_SameLine(0, 2);
											imgui_TextColored(mana.r, mana.g, mana.b, 1.0f, state.DisplayManaCurrent);
											imgui_SameLine(0, 0); imgui_Text("/");
											imgui_SameLine(0, 0);
											imgui_TextColored(0, 1, 0, 1.0f, state.DisplayManaMax);
										}
										float progressBarStartPosX = imgui_GetCursorPosX();
										float progressBarStartPosY = imgui_GetCursorPosY();
										using (var style = PushStyle.Aquire())
										{
											style.PushStyleColor((int)ImGuiCol.PlotHistogram, 0, 0, 1, 1); //blue
											using (var push = Push.Aquire())
											{
												push.PushItemWidth(-1);
												uint colorStart = GetColor(0, 0, 100, 255);
												uint colorEnd = GetColor(50, 50, 255, 100);
												E3ImGUI.ProgressBarGradient((float)state.PlayerManaPercent / 100f, sizeOfHPText, 0, colorStart, colorEnd);
											}
										}
										float[] barPos = imgui_GetItemRectMin();
										float[] barSize = imgui_GetItemRectSize();

										if (state.PlayerEndPercent > 0)
										{
											var end2 = state.PlayerEndColor;
											imgui_SameLine(0, 0);
											imgui_SetCursorPosX(progressBarStartPosX);
											imgui_SetCursorPosY(progressBarStartPosY + barSize[1] - 5);
											using (var style = PushStyle.Aquire())
											{
												style.PushStyleColor((int)ImGuiCol.PlotHistogram, state.DiscProgressBarColor[0], state.DiscProgressBarColor[1], state.DiscProgressBarColor[2], 1);
												float widthOfColumn = imgui_GetContentRegionAvailX();
												using (var push = Push.Aquire())
												{
													push.PushItemWidth(-1);
													uint colorStart = GetColor(140, 165, 0, 255);
													uint colorEnd = GetColor(255, 255, 0, 100);
													E3ImGUI.ProgressBarGradient((float)state.PlayerEndPercent / 100f, sizeOfHPText, 5, colorStart, colorEnd, showpercent: false);
												}
											}
										}

									}
									else
									{

										var end = state.PlayerEndColor;

										if (!state.ShowEndAsPercent)
										{
											imgui_Text("EN:");
											imgui_SameLine(0, 2);
											imgui_TextColored(end.r, end.g, end.b, 1.0f, state.DisplayEndCurrent);
											imgui_SameLine(0, 0); imgui_Text("/");
											imgui_SameLine(0, 0);
											imgui_TextColored(0, 1, 0, 1.0f, state.DisplayEndMax);
										}
										using (var style = PushStyle.Aquire())
										{
											style.PushStyleColor((int)ImGuiCol.PlotHistogram, state.DiscProgressBarColor[0], state.DiscProgressBarColor[1], state.DiscProgressBarColor[2], state.DiscProgressBarColor[3]); //Yellow?
											using (var push = Push.Aquire())
											{
												push.PushItemWidth(-1);
												uint colorStart = GetColor(140, 165, 0, 255);
												uint colorEnd = GetColor(255, 255, 50, 100);
												E3ImGUI.ProgressBarGradient((float)state.PlayerEndPercent / 100f, sizeOfHPText, 0, colorStart, colorEnd, showpercent: true);
											}
										}
									}

								}
								if (columnSections[i] == "disc")
								{
									using (var style = PushStyle.Aquire())
									{
										style.PushStyleColor((int)ImGuiCol.PlotHistogram, state.DiscProgressBarColor[0], state.DiscProgressBarColor[1], state.DiscProgressBarColor[2], state.DiscProgressBarColor[3]);

										float activeDiscSize = imgui_CalcTextSizeX(state.ActiveDisc);
										int currentFontSize = state.SelectedFontSize;
										using (var discFont = IMGUI_Fonts.Aquire())
										{
											while (activeDiscSize > sizeOfHPText)
											{
												currentFontSize--;
												discFont.PushFontSize(currentFontSize);
												activeDiscSize = imgui_CalcTextSizeX(state.ActiveDisc);
											}

											imgui_TextColored(0.95f, 0.85f, 0.35f, 1.0f, state.ActiveDisc);

										}
										using (var push = Push.Aquire())
										{
											push.PushItemWidth(-1);
											uint colorStart = GetColor(140, 165, 0, 255);
											uint colorEnd = GetColor(255, 255, 50, 100);

											float x = imgui_GetCursorScreenPosX();
											float y = imgui_GetCursorScreenPosY();
											E3ImGUI.ProgressBarGradient((float)state.ActiveDiscPercentLeft / 100f, sizeOfHPText, 0, colorStart, colorEnd, showpercent: true);
											imgui_GetWindowDrawList_AddText(x, y, GetColor(255, 255, 255, 255), state.Display_ActiveDiscTimeleft);
										}
									}
								}

							}
						}
					}
				}

				if (state.ShowCastBar) RenderPlayerCastBar(state);

				float borderTop = underlayStartY - pad;
				float borderEndY = imgui_GetCursorScreenPosY();

				float t = 2f;
				uint borderColor = GetColor(1, 0, 0, 0.8f);


				if (state.InCombat) //if not a song
				{
					var buffState = _state.GetState<State_BuffWindow>();

					Int64 timeDelta = Core.StopWatch.ElapsedMilliseconds % 3000;
					long alpha = (Int64)(timeDelta * buffState.FadeRatio);

					imgui_GetWindowDrawList_AddRect(borderX, borderTop, borderX + borderW - 1, borderEndY, GetColor(255, 0, 0, 255 - (uint)alpha), 0f, 0, 2f);

				}
				//else
				//{
				//	imgui_GetWindowDrawList_AddRect(borderX, borderTop, borderX + borderW - 1, borderEndY, borderColor, 0f, 0, 2f);

				//}

				//imgui_SetCursorPosX(underlayStartX);
				//imgui_SetCursorPosY(underlayStartY);

			}
		}
		// The cast bar's entries in the player info context menu. The docked and detached menus pass their own ids.
		private static void RenderPlayerCastBarSettings(State_PlayerInfoWindow state, string showId, string colorId)
		{
			if (imgui_Checkbox(showId, state.ShowCastBar))
				state.ShowCastBar = imgui_Checkbox_Get(showId);
			imgui_SameLine(0);
			imgui_Text("Cast Bar");

			if (!state.ShowCastBar) return;

			imgui_Text("Cast bar color picker");
			imgui_SetNextItemWidth(150.0f);
			float[] color = state.CastBarColor;
			if (imgui_ColorPicker4_Float(colorId, color[0], color[1], color[2], color[3], 0))
			{
				float[] newColors = imgui_ColorPicker_GetRGBA_Float(colorId);
				color[0] = newColors[0];
				color[1] = newColors[1];
				color[2] = newColors[2];
				color[3] = newColors[3];
				state.IsDirty = true;
			}
		}
		// The local player's cast bar: drawn whenever it is switched on, so the window does not change size when a cast starts or ends.
		// The bar is a quarter of a normal bar's height, centred in a row one text line high so the seconds left
		// can sit over its middle without running into the rows around it. Nothing here allocates: the text comes
		// from E3ImGUI.SecondsString's cache and the drawing goes straight to the draw list.
		private static void RenderPlayerCastBar(State_PlayerInfoWindow state)
		{
			float x = imgui_GetCursorScreenPosX();
			float y = imgui_GetCursorScreenPosY();
			float width = imgui_GetContentRegionAvailX();
			float rowHeight = imgui_GetTextLineHeight();
			float barHeight = Math.Max(2f, imgui_GetFrameHeight() / 4f);

			imgui_Internal_ItemSize(width, rowHeight, 1f);
			imgui_Internal_ItemAdd(x, y, x + width, y + rowHeight);

			float barTop = y + (rowHeight - barHeight) / 2f;
			imgui_GetWindowDrawList_AddRectFilled(x, barTop, x + width, barTop + barHeight, imgui_GetColorU32((int)ImGuiCol.FrameBg, 1));

			if (state.CastSpellID <= 0 || state.CastTotalMs <= 0) return;

			Int64 castLeft = state.CastEndTimeStamp - Core.StopWatch.ElapsedMilliseconds;
			if (castLeft < 0) castLeft = 0;
			float fraction = 1f - (castLeft / (float)state.CastTotalMs);
			if (fraction < 0f) fraction = 0f;
			if (fraction > 1f) fraction = 1f;

			if (fraction > 0f)
			{
				// Same gradient shape as the other player bars: a darker shade of the colour fading up to the colour itself.
				float[] c = state.CastBarColor;
				uint colorStart = GetColor(c[0] * 0.45f, c[1] * 0.45f, c[2] * 0.45f, c[3]);
				uint colorEnd = GetColor(c[0], c[1], c[2], c[3]);
				imgui_GetWindowDrawList_AddRectFilledMultiColor(x, barTop, x + width * fraction, barTop + barHeight, colorStart, colorEnd, colorEnd, colorStart);
			}

			string secondsLeft = E3ImGUI.SecondsString((Int32)(castLeft / 10));
			float textWidth = imgui_CalcTextSizeX(secondsLeft);
			imgui_GetWindowDrawList_AddText(x + (width - textWidth) / 2f, y, GetColor(255, 255, 255, 255), secondsLeft);
		}
	}
}
