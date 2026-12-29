using CommunityToolkit.HighPerformance.Buffers;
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
		private static void RenderPartyWindow()
		{
			var state = _state.GetState<State_PartyWindow>();
			RenderHudWindow(state, state.WindowAlpha, state.Locked, RefreshGroupInfo, RenderGroupTable, 20, 20, 400, 300);
		}
		private static TableRow_GroupInfo RefreshGroupInfo_GetRowDataForPartyMember(string user)
		{
			TableRow_GroupInfo row = null;

			if (_groupInfoCache.TryGetValue(user, out var gi))
			{
				row = gi;
			}
			else
			{
				row = new TableRow_GroupInfo();

			}

			int hp = MQ.Query<Int32>($"${{Group.Member[{user}].PctHPs}}");

			row.PetHPPercent = MQ.Query<Int32>($"${{Group.Member[{user}].Spawn.Pet.CurrentHPs}}"); //user;
			decimal distance = MQ.Query<Decimal>($"${{Group.Member[{user}].Spawn.Distance3D}}");
			row.Distance = e3util.GetDecimalString(distance);


			if (distance == 0)
			{
				row.Distance = "--";

			}
			else
			{
				row.Distance = e3util.GetDecimalString(distance);
				row.DistanceColor = GetDistanceSeverityColor((double)distance);
			}
			row.Name = user;
			row.DisplayName = user;
			row.DisplayNameColor = (0.275f, 0.860f, 0.85f, 1);
			Int32 mana = MQ.Query<Int32>($"${{Group.Member[{user}].PctMana}}");
			if (mana == 0)
			{
				row.Mana = "-";
			}
			else
			{
				row.Mana = PercentString(mana);

			}
			row.ManaColor = GetResourceSeverityColor(mana);

			Int32 endurance = MQ.Query<Int32>($"${{Group.Member[{user}].PctEndurance}}");
			row.Endurance = PercentString(endurance);
			row.EndColor = GetResourceSeverityColor(endurance);
			row.HPPercent = hp;
			row.HP = PercentString(hp);
			row.HPColor = GetResourceSeverityColor(hp);
			Int32 aggroPct = MQ.Query<Int32>($"${{Group.Member[{user}].PctAggro}}");

			if (aggroPct > 0)
			{
				row.AggroPct = aggroPct.ToString();

			}
			else
			{
				row.AggroPct = "-";
			}
			row.AggroColor = GetAggroSeverityColor(aggroPct);
			row.XtargetAggroPct = "-";
			row.XtargetMinAggroPct = "-";
			return row;
		}
		private static TableRow_GroupInfo RefreshGroupInfo_GetRowDataForBot(string user)
		{
			//if (user == E3.CurrentName) continue;

			string casting = E3.Bots.Query<String>(user, "${Me.Casting}");
			double x, y, z = 0;


			Int32 mana, endurance, hp, aggroPct, aggroPctXtarget, aggroPctMinXtarget, pet_pctHealth;
			hp = E3.Bots.Query<Int32>(user, "${Me.PctHPs}");
			mana = E3.Bots.Query<Int32>(user, "${Me.PctMana}");
			endurance = E3.Bots.Query<Int32>(user, "${Me.PctEndurance}");
			aggroPct = E3.Bots.Query<Int32>(user, "${Me.PctAggro}");

			aggroPctXtarget = E3.Bots.Query<Int32>(user, "${Me.XTargetMaxAggro}");
			aggroPctMinXtarget = E3.Bots.Query<Int32>(user, "${Me.XTargetMinAggro}");
			pet_pctHealth = E3.Bots.Query<Int32>(user, "${Me.Pet.CurrentHPs}");

			x = E3.Bots.Query<Double>(user, "${Me.X}");
			y = E3.Bots.Query<Double>(user, "${Me.Y}");
			z = E3.Bots.Query<Double>(user, "${Me.Z}");

			Int32 zoneid = E3.Bots.Query<Int32>(user, "${Me.ZoneID}");
			string zonename = E3.Bots.Query<string>(user, "${Me.ZoneShortName}");
			Decimal distance = 0;
			bool isInvis = false;
			isInvis = E3.Bots.Query<bool>(user, "${Me.IsInvis}");
			bool isInvul = false;
			isInvul = E3.Bots.Query<bool>(user, "${Me.Invulnerable}");

			TableRow_GroupInfo row = null;

			if (_groupInfoCache.TryGetValue(user, out var gi))
			{
				row = gi;
			}
			else
			{
				row = new TableRow_GroupInfo();
			}

			if (row.Name != String.Empty)
			{
				row.Name = user;
			}

			if (_spawns.TryByName(user, out var spawn, useCurrentCache: true))
			{
				x = E3.Loc_X - x;
				y = E3.Loc_Y - y;
				z = E3.Loc_Z - z;
				//we can calculate distance
				distance = (Decimal)Math.Sqrt(x * x + y * y + z * z);
				row.InZone = true;
			}

			row.PetHPPercent = pet_pctHealth;

			if (distance < 0.5m)
			{
				row.Distance = zonename;
			}
			else
			{
				row.Distance = e3util.GetDecimalString(distance);
				row.DistanceColor = GetDistanceSeverityColor((double)distance);
			}

			if (!row.InZone)
			{
				row.DisplayName = "<" + user + ">";
				row.DisplayNameColor = (0.427f, 0.595f, 0.610f, 1); //grayish
			}
			else if (isInvis)
			{
				row.DisplayName = "(" + user + ")";
				row.DisplayNameColor = (0.427f, 0.595f, 0.610f, 1); //grayish
			}
			else if (isInvul)
			{
				row.DisplayName = "[" + user + "]";
				row.DisplayNameColor = (0.950f, 0.910f, 0.143f, 1); //GOLD
			}
			else
			{
				row.DisplayName = user;
				//row.DisplayNameColor = (0.275f, 0.860f, 0.85f,1);
			}
			if (mana == 0)
			{
				row.Mana = "-";
			}
			else
			{
				row.Mana = PercentString(mana);

			}
			row.ManaColor = GetResourceSeverityColor(mana);


			row.Endurance = PercentString(endurance);
			row.EndColor = GetResourceSeverityColor(endurance);
			row.HPPercent = hp;
			row.HP = PercentString(hp);
			row.HPColor = GetResourceSeverityColor(hp);

			if (aggroPct > 0)
			{
				row.AggroPct = aggroPct.ToString();

			}
			else
			{
				row.AggroPct = "-";
			}
			row.AggroColor = GetAggroSeverityColor(aggroPct);

			if (aggroPctXtarget > 0)
			{
				row.XtargetAggroPct = aggroPctXtarget.ToString();

			}
			else
			{
				row.XtargetAggroPct = "-";
			}
			row.AggroXTargetColor = GetAggroSeverityColor(aggroPctXtarget);
			if (aggroPctMinXtarget > 0)
			{
				row.XtargetMinAggroPct = aggroPctMinXtarget.ToString();

			}
			else
			{
				row.XtargetMinAggroPct = "-";
			}
			row.AggroMinXTargetColor = GetAggroSeverityColor(aggroPctMinXtarget);

			return row;

		}
		private static void RefreshGroupInfo()
		{
			try
			{
				var state = _state.GetState<State_PartyWindow>();

				if (!e3util.ShouldCheck(ref state.LastUpdated, state.LastUpdateInterval)) return;
				state.GroupInfo.Clear();
				state.GroupMembersAdded.Clear();

				//get the connected bots.
				List<string> users;
				if (state.PeerSortOrder == "By Class")
				{
					users = E3.Bots.BotsConnected(readOnly: true); ; //this is a direct cache value, do not edit

					List<Spawn> sortedUsers = new List<Spawn>();
					foreach (var user in users)
					{
						if (_spawns.TryByName(user, out var s))
						{
							sortedUsers.Add(s);
						}
					}
					sortedUsers = sortedUsers.OrderBy(x => x.ClassShortName).ToList();
					users = new List<string>(sortedUsers.Select(x => x.Name).ToList());
				}
				else
				{
					users = E3.Bots.BotsConnected(readOnly: true); //this is a direct cache value, do not edit
				}



				//users.Sort();
				if (state.PeerSortOrder == "Me On Top")
				{
					var row = RefreshGroupInfo_GetRowDataForBot(E3.CurrentName);
					state.GroupInfo.Add(row);
					state.GroupMembersAdded.Add(E3.CurrentName);
				}
				foreach (var user in users)
				{
					if (state.GroupMembersAdded.Contains(user)) continue;
					if (state.ShowGroupOnly)
					{
						bool InGroup = false;
						if (Basics.GroupMemberNamesLookup.ContainsKey(user)) InGroup = true;
						if (!InGroup) continue;
					}
					else
					{
						bool inGroupOrRaid = false;
						if (Basics.GroupMemberNamesLookup.ContainsKey(user)) inGroupOrRaid = true;
						if (!inGroupOrRaid && Basics.RaidMemberNamesLookup.ContainsKey(user)) inGroupOrRaid = true;
						if (!inGroupOrRaid) continue;
					}

					var row = RefreshGroupInfo_GetRowDataForBot(user);
					state.GroupInfo.Add(row);

					if (!state.GroupMembersAdded.Contains(user)) state.GroupMembersAdded.Add(user);
				}
				foreach (var user in Basics.GroupMemberNames)
				{
					if (state.GroupMembersAdded.Contains(user)) continue;
					var row = RefreshGroupInfo_GetRowDataForPartyMember(user);
					state.GroupInfo.Add(row);
				}
			}
			catch (Exception ex)
			{
				MQ.WriteDelayed($"Issue in RefreshGroupInfo. Message:{ex.Message}  Stack:{ex.StackTrace}");

			}




		}
		private static void RenderGroupTable()
		{

			var state = _state.GetState<State_PartyWindow>();

			float widthOfWindow = imgui_GetContentRegionAvailX();

			if (state.ShowTickTimer)
			{
				//Int64 metronome = Core.StopWatch.ElapsedMilliseconds - Alerts.LastTickSeen;
				//imgui_ProgressBar(((float)(metronome%6000)/(float)6000), 20, (int)widthOfWindow, String.Empty);
			}

			using (var table = ImGUITable.Aquire())
			{
				int tableFlags = (int)(ImGuiTableFlags.ImGuiTableFlags_Resizable |
									  ImGuiTableFlags.ImGuiTableFlags_BordersOuter |
									  ImGuiTableFlags.ImGuiTableFlags_BordersInnerV |
									  ImGuiTableFlags.ImGuiTableFlags_RowBg | ImGuiTableFlags.ImGuiTableFlags_Reorderable | ImGuiTableFlags.ImGuiTableFlags_NoPadInnerX
									  );

				state.ColumNameBuffer.Clear();
				state.ColumNameBuffer.Add("Name");
				// Calculate visible column count (Name is always visible)
				int columnCount = 1;

				if (state.ShowColumnAggro) { columnCount++; state.ColumNameBuffer.Add("A"); }
				if (state.ShowColumnAggroXTarget) { columnCount++; state.ColumNameBuffer.Add("AX"); }
				if (state.ShowColumnHP) { columnCount++; state.ColumNameBuffer.Add("HP"); }
				if (state.ShowColumnEnd) { columnCount++; state.ColumNameBuffer.Add("End"); }
				if (state.ShowColumnMana) { columnCount++; state.ColumNameBuffer.Add("Mana"); }
				if (state.ShowColumnDistance) { columnCount++; state.ColumNameBuffer.Add("Dist"); }
				if (state.ShowColumnAggroMinXTarget) { columnCount++; state.ColumNameBuffer.Add("AMX"); }
				using (var stylevar = PushStyle.Aquire())
				{
					stylevar.PushStyleVarVec2((int)ImGuiStyleVar.CellPadding, 0, 0);
					stylevar.PushStyleVarVec2((int)ImGuiStyleVar.FramePadding, 0, 0);

					if (table.BeginTable(IMGUI_TABLE_GROUP_ID, columnCount, tableFlags, 0f, 0))
					{

						for (Int32 i = 0; i < columnCount; i++)
						{
							imgui_TableSetupColumn_Default(state.ColumNameBuffer[i]);
						}

						for (Int32 i = 0; i < columnCount; i++)
						{
							imgui_TableNextColumn();
							imgui_TableHeader(state.ColumNameBuffer[i]);

							using (var popup = ImGUIPopUpContext.Aquire())
							{
								int flags = ImGuiPopupFlags.MouseButtonRight;
								if (popup.BeginPopupContextItemPerf("Hud_GroupTableHeaderContext", "##GroupTableHeaderContext-", i, flags))
								{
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
									RenderHudWindow_CommonMenuItems(state);


									imgui_Separator();
									if (imgui_Checkbox("##groupInfo_ShowGroupOnly", state.ShowGroupOnly))
									{
										state.ShowGroupOnly = imgui_Checkbox_Get("##groupInfo_ShowGroupOnly");
									}
									imgui_SameLine(0);
									imgui_Text("Show Only Group");
									imgui_Separator();
									using (var style = PushStyle.Aquire())
									{
										style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
										imgui_Text("Show Columns");

									}
									if (imgui_Checkbox("##col_hp", state.ShowColumnHP))
										state.ShowColumnHP = imgui_Checkbox_Get("##col_hp");
									imgui_SameLine(0);
									imgui_Text("HP");
									if (imgui_Checkbox("##col_hp_bar", state.DisplayHPBar))
										state.DisplayHPBar = imgui_Checkbox_Get("##col_hp_bar");
									imgui_SameLine(0);
									imgui_Text("Show HP Bar where Name is");

									if (imgui_Checkbox("##col_end", state.ShowColumnEnd))
										state.ShowColumnEnd = imgui_Checkbox_Get("##col_end");
									imgui_SameLine(0);
									imgui_Text("Endurance");

									if (imgui_Checkbox("##col_mana", state.ShowColumnMana))
										state.ShowColumnMana = imgui_Checkbox_Get("##col_mana");
									imgui_SameLine(0);
									imgui_Text("Mana");

									if (imgui_Checkbox("##col_dist", state.ShowColumnDistance))
										state.ShowColumnDistance = imgui_Checkbox_Get("##col_dist");
									imgui_SameLine(0);
									imgui_Text("Distance");
									if (imgui_Checkbox("##col_aggro", state.ShowColumnAggro))
										state.ShowColumnAggro = imgui_Checkbox_Get("##col_aggro");
									imgui_SameLine(0);
									imgui_Text("Aggro");

									if (imgui_Checkbox("##col_aggroXTarMax", state.ShowColumnAggroXTarget))
										state.ShowColumnAggroXTarget = imgui_Checkbox_Get("##col_aggroXTarMax");
									imgui_SameLine(0);
									imgui_Text("AggroXTar Max");

									if (imgui_Checkbox("##col_aggroMinXTarMax", state.ShowColumnAggroMinXTarget))
										state.ShowColumnAggroMinXTarget = imgui_Checkbox_Get("##col_aggroMinXTarMax");
									imgui_SameLine(0);
									imgui_Text("AggroXTar Min");

									imgui_Separator();
									using (var style = PushStyle.Aquire())
									{
										style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
										imgui_Text("Show/Hide");
									}

									imgui_Separator();

									if (imgui_Checkbox("##show_tick_timer", state.ShowTickTimer))
										state.ShowTickTimer = imgui_Checkbox_Get("##show_tick_timer");
									imgui_SameLine(0);
									imgui_Text("Tick Timer");

									imgui_Separator();
									using (var style = PushStyle.Aquire())
									{
										style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
										imgui_Text("Font");
									}


									using (var combo = ImGUICombo.Aquire())
									{
										if (combo.BeginCombo("##Select Font for GroupTable", state.SelectedFont))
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
									using (var style = PushStyle.Aquire())
									{
										style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
										imgui_Text("Font Size");
									}

									string keyForInput = "";
									ValueStringBuilder sb = new ValueStringBuilder(64);
									try
									{
										sb.Append("##E3Hud_Hub_fontsize_set-");
										sb.Append(e3util.GetIntStr(i));
										keyForInput = StringPool.Shared.GetOrAdd(sb.AsSpan());
									}
									finally
									{
										sb.Dispose();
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
										imgui_Text("Left Click Action");
									}


									using (var combo = ImGUICombo.Aquire())
									{
										if (combo.BeginCombo("##Select LeftClickAction", state.LeftClickAction))
										{
											foreach (var action in state.LeftClickActions)
											{
												bool sel = string.Equals(state.LeftClickAction, action, StringComparison.OrdinalIgnoreCase);

												if (imgui_Selectable($"{action}##leftclick", sel))
												{
													state.LeftClickAction = action;
												}
											}
										}
									}
									imgui_Separator();
									using (var style = PushStyle.Aquire())
									{
										style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
										imgui_Text("Peer Sort Order");
									}
									using (var combo = ImGUICombo.Aquire())
									{
										if (combo.BeginCombo("##Select PeerSortOrder", state.PeerSortOrder))
										{
											foreach (var order in state.PeerSortOrders)
											{
												bool sel = string.Equals(state.PeerSortOrder, order, StringComparison.OrdinalIgnoreCase);

												if (imgui_Selectable($"{order}##peersort", sel))
												{
													state.PeerSortOrder = order;
												}
											}
										}
									}
									imgui_Separator();
									using (var style = PushStyle.Aquire())
									{
										style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
										imgui_Text("Alpha");
									}


									keyForInput = "";
									ValueStringBuilder sb2 = new ValueStringBuilder(64);
									try
									{
										sb2.Append("##E3Hud_Hub_alpha_set-");
										sb2.Append(e3util.GetIntStr(i));
										keyForInput = StringPool.Shared.GetOrAdd(sb2.AsSpan());
									}
									finally
									{
										sb2.Dispose();
									}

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
										imgui_InputInt_Clear(keyForInput);
									}


									imgui_Separator();
									using (var style = PushStyle.Aquire())
									{
										style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
										imgui_Text("Name Color:");
									}

									imgui_Separator();
									imgui_SetNextItemWidth(150.0f);
									if (imgui_ColorPicker4_Float("##NameColorPicker", state.NameColor[0], state.NameColor[1], state.NameColor[2], state.NameColor[3], 0))
									{

										float[] newColors = imgui_ColorPicker_GetRGBA_Float("##NameColorPicker");
										state.NameColor[0] = newColors[0];
										state.NameColor[1] = newColors[1];
										state.NameColor[2] = newColors[2];
										state.NameColor[3] = newColors[3];
										state.IsDirty = true;
									}
								}
							}

						}
						using (var imguiFont = IMGUI_Fonts.Aquire())
						{
							imguiFont.PushFont(state.SelectedFont);
							imguiFont.PushFontSize(state.SelectedFontSize);
							List<TableRow_GroupInfo> currentStats = state.GroupInfo;

							Int32 rowCount = 0;
							foreach (var stats in currentStats)
							{
								rowCount++;
								imgui_TableNextRow();
								imgui_TableNextColumn();
								//just always have the row not be selected
								bool is_row_selected = false;//(state.SelectedRow == rowCount);

								string rowID = String.Empty;
								ValueStringBuilder sb = new ValueStringBuilder(64);
								try
								{
									sb.Append("##row_selected_");
									sb.Append(e3util.GetIntStr(rowCount));
									sb.Append(")");
									rowID = StringPool.Shared.GetOrAdd(sb.AsSpan());
								}
								finally
								{
									sb.Dispose();
								}
								if (imgui_Selectable_WithFlags(rowID, is_row_selected, (int)(ImGuiSelectableFlags.ImGuiSelectableFlags_SpanAllColumns | ImGuiSelectableFlags.ImGuiSelectableFlags_AllowOverlap)))
								{
									//state.SelectedRow = rowCount;
									//state.SelectedToonName = stats.Name;

									switch (state.LeftClickAction)
									{
										case "Foreground":
											{
												string command = $"/e3bct {stats.Name} /foreground";
												E3ImGUI.MQCommandQueue.Enqueue(command);
											}
											break;
										case "ViewBuffs":
											{
												state.SelectedToonForBuffs = stats.Name;
												if (state.SelectedToonForBuffs == E3.CurrentName) state.SelectedToonForBuffs = String.Empty;
											}
											break;
										case "NavToToon":
											if (_spawns.TryByName(stats.Name, out var spawnsNav, useCurrentCache: true))
											{
												string command = $"/nav id {spawnsNav.ID}";
												E3ImGUI.MQCommandQueue.Enqueue(command);
											}
											break;
										case "Target":
										default:
											if (_spawns.TryByName(stats.Name, out var targertspawn, useCurrentCache: true))
											{
												string command = $"/target id {targertspawn.ID}";
												E3ImGUI.MQCommandQueue.Enqueue(command);

											}
											else
											{
												//need to check if they have a corpse in zone
												string corpseName = stats.Name + "'s corpse";
												List<Int32> spawnList = _spawns.GetIDs();
												foreach (var spawnid in spawnList)
												{
													if (_spawns.TryByID(spawnid, out var corpseSpawn, useCurrentCache: true))
													{
														if (corpseSpawn.CleanName.StartsWith(corpseName))
														{
															string command = $"/target id {corpseSpawn.ID}";
															E3ImGUI.MQCommandQueue.Enqueue(command);
															break;
														}
													}
												}
											}
											break;
									}

								}
								using (var popup = ImGUIPopUpContext.Aquire())
								{
									if (popup.BeginPopupContextItemPerf("Hub_RenderGroupTablePopupRows", "##row_selected_context_", rowCount, ImGuiPopupFlags.MouseButtonRight))
									{

										using (var style = PushStyle.Aquire())
										{
											style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
											imgui_Text(stats.Name);
											imgui_Separator();

											///click left target
											///
											if (imgui_MenuItem("Trade Item on Cursor"))
											{
												if (_spawns.TryByName(stats.Name, out var spawns, useCurrentCache: true))
												{
													if (spawns.Distance3D > 19)
													{
														E3.Bots.Broadcast($"{spawns.CleanName} is too far away, get closer");
													}
													else
													{
														string command = $"/target id {spawns.ID}";
														E3ImGUI.MQCommandQueue.Enqueue(command);
														command = $"/click left target";
														E3ImGUI.MQCommandQueue.Enqueue(command);
													}

												}
											}
											if (imgui_MenuItem("Toon buffs"))
											{
												state.SelectedToonForBuffs = stats.Name;
												if (state.SelectedToonForBuffs == E3.CurrentName) state.SelectedToonForBuffs = String.Empty;
											}
											if (imgui_MenuItem("Nav to Toon"))
											{
												if (_spawns.TryByName(stats.Name, out var spawns, useCurrentCache: true))
												{
													string command = $"/nav id {spawns.ID}";
													E3ImGUI.MQCommandQueue.Enqueue(command);
												}
											}
											if (imgui_MenuItem("Nav Toon to us"))
											{
												if (_spawns.TryByName(E3.CurrentName, out var spawns, useCurrentCache: true))
												{
													string command = $"/e3bct {stats.Name} /nav id {spawns.ID}";
													E3ImGUI.MQCommandQueue.Enqueue(command);
												}
											}
											if (imgui_MenuItem("Foreground Toon"))
											{
												string command = $"/e3bct {stats.Name} /foreground";
												E3ImGUI.MQCommandQueue.Enqueue(command);
											}
										}
									}
								}

								//float sizeX = imgui_CalcTextSizeX(stats.DisplayName);

								if (state.DisplayHPBar)
								{
									imgui_SameLine(0, 0);
									float progressBarStartPosX = imgui_GetCursorPosX();
									float progressBarStartPosY = imgui_GetCursorPosY();
									using (var style = PushStyle.Aquire())
									{
										style.PushStyleColor((int)ImGuiCol.PlotHistogram, state.HealthBarColor[0], state.HealthBarColor[1], state.HealthBarColor[2], state.HealthBarColor[3]);
										style.PushStyleColor((int)ImGuiCol.FrameBg, 0, 0, 0, 0f);
										float widthOfColumn = imgui_GetContentRegionAvailX();
										imgui_ProgressBar(((float)stats.HPPercent / (float)100), 20, widthOfColumn, "");
									}

									float[] barPos = imgui_GetItemRectMin();
									float[] barSize = imgui_GetItemRectSize();
									float[] textSize = imgui_CalcTextSize(stats.DisplayName);

									//this centers the text
									//float textPosX = barPos[0] + (barSize[0] - textSize[0]) * 0.5f;
									float textPosX = barPos[0];

									float textPosY = barPos[1] + (barSize[1] - textSize[1]) * 0.5f;

									if (stats.DisplayNameColor.r != 0f && stats.DisplayNameColor.g != 0f && stats.DisplayNameColor.b != 0f && stats.DisplayNameColor.a != 0f)
									{

										imgui_GetWindowDrawList_AddText(textPosX, textPosY, GetColor(stats.DisplayNameColor.r, stats.DisplayNameColor.g, stats.DisplayNameColor.b, state.NameColor[3]), stats.DisplayName);
									}
									else
									{
										imgui_GetWindowDrawList_AddText(textPosX, textPosY, GetColor(state.NameColor[0], state.NameColor[1], state.NameColor[2], state.NameColor[3]), stats.DisplayName);

									}

									if (stats.PetHPPercent > 0)
									{
										imgui_SameLine(0, 0);
										imgui_SetCursorPosX(progressBarStartPosX);
										imgui_SetCursorPosY(progressBarStartPosY + barSize[1] - 5);
										using (var style = PushStyle.Aquire())
										{
											style.PushStyleColor((int)ImGuiCol.PlotHistogram, state.PetHealthBarColor[0], state.PetHealthBarColor[1], state.PetHealthBarColor[2], state.PetHealthBarColor[3]);
											style.PushStyleColor((int)ImGuiCol.FrameBg, 0, 0, 0, 0f);
											float widthOfColumn = imgui_GetContentRegionAvailX();
											imgui_ProgressBar(((float)stats.PetHPPercent / (float)100), 5, widthOfColumn, "");
										}
									}

								}
								else
								{
									imgui_SameLine(0);

									if (stats.DisplayNameColor.r != 0 && stats.DisplayNameColor.g != 0 && stats.DisplayNameColor.b != 0 && stats.DisplayNameColor.a != 0)
									{

										imgui_TextColored(stats.DisplayNameColor.r, stats.DisplayNameColor.g, stats.DisplayNameColor.b, state.NameColor[3], stats.DisplayName);
									}
									else
									{

										imgui_TextColored(state.NameColor[0], state.NameColor[1], state.NameColor[2], state.NameColor[3], stats.DisplayName);

									}

								}
								var c = stats.DisplayNameColor;

								if (state.ShowColumnAggro)
								{
									imgui_TableNextColumn();
									c = stats.AggroColor;
									imgui_TextColored(c.r, c.g, c.b, 1.0f, stats.AggroPct);

								}
								if (state.ShowColumnAggroXTarget)
								{
									imgui_TableNextColumn();
									c = stats.AggroColor;
									imgui_TextColored(c.r, c.g, c.b, 1.0f, stats.XtargetAggroPct);

								}
								if (state.ShowColumnHP)
								{
									imgui_TableNextColumn();
									c = stats.HPColor;
									imgui_TextColored(c.r, c.g, c.b, 1.0f, stats.HP);
								}
								if (state.ShowColumnEnd)
								{
									imgui_TableNextColumn();
									c = stats.EndColor;
									imgui_TextColored(c.r, c.g, c.b, 1.0f, stats.Endurance);
								}
								if (state.ShowColumnMana)
								{
									imgui_TableNextColumn();
									c = stats.ManaColor;
									imgui_TextColored(c.r, c.g, c.b, 1.0f, stats.Mana);
								}
								if (state.ShowColumnDistance)
								{
									imgui_TableNextColumn();
									if (double.TryParse(stats.Distance, out _))
									{
										c = stats.DistanceColor;
										imgui_TextColored(c.r, c.g, c.b, 1.0f, stats.Distance);
									}
									else
									{
										imgui_Text(stats.Distance);
									}
								}

								if (state.ShowColumnAggroMinXTarget)
								{
									imgui_TableNextColumn();
									c = stats.AggroColor;
									imgui_TextColored(c.r, c.g, c.b, 1.0f, stats.XtargetMinAggroPct);

								}

							}
						}
					}
				}

			}

		}
	}
}
