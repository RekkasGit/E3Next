using CommunityToolkit.HighPerformance.Buffers;
using E3Core.Processors;
using E3Core.Utility;
using MonoCore;
using System;
using System.Runtime.InteropServices;
using System.Text;
using static MonoCore.E3ImGUI;

namespace E3Core.UI.Windows.Hud
{
	public static partial class HudHubWindow
	{
		private static void RenderTargetWindow()
		{
			var state = _state.GetState<State_TargetInfoWindow>();
			RenderHudWindow(state, state.WindowAlpha, state.Locked, RefreshTargetInfo, RenderTargetInfo, 430, 320, 300, 120);
		}
		private static void RefreshTargetInfo()
		{
			var state = _state.GetState<State_TargetInfoWindow>();
			if (!e3util.ShouldCheck(ref state.TargetInfoLastUpdated, state.TargetInfoUpdateInterval)) return;

			Int32 targetID = MQ.Query<Int32>("${Target.ID}");

			if (targetID <1)
			{
				state.HasTarget = false;
				state.TargetID = 0;

				return;
			}

			state.HasTarget = true;

			//if (state.NoTargetTextWidth == 0)
			//{
			//	state.NoTargetTextWidth = imgui_CalcTextSizeX(state.NoTargetText);
			//}


			if (_spawns.TryByID(targetID, out var spawn, useCurrentCache: true))
			{



				if (spawn.CleanName != state.TargetName)
				{
					state.PreviousTargetName = state.TargetName;
					state.TargetName = spawn.CleanName;
					state.TargetRawName = spawn.Name;
					state.Display_TargetName = $"{state.TargetName} ({targetID})";
					state.TargetNameSize = imgui_CalcTextSizeX(state.TargetName);
					state.TypeDesc = spawn.TypeDesc;
				}
				state.TargetID = spawn.ID;
				state.TargetHP = MQ.Query<Int32>("${Target.PctHPs}");

				//if (spawn.Dead) state.TargetHP = 0;


				state.TargetLevel = spawn.Level;
				state.TargetClassName = spawn.ClassShortName;
				state.TargetDistance = spawn.Distance3D;
				state.TargetDistanceString = e3util.GetDecimalString(Math.Round((Decimal)spawn.Distance3D, 2));
				state.TargetNameColor = GetConColorRGB(spawn.ConColorID);
				state.TargetDistanceColor = GetDistanceSeverityColor(spawn.Distance3D);
				string bodyDesc = spawn.BodyTypeDesc == "Humanoid" ? spawn.RaceName : spawn.BodyTypeDesc;
				string className = spawn.ClassShortName == String.Empty ? spawn.ClassName : spawn.ClassShortName;

				ValueStringBuilder sb = new ValueStringBuilder(64);
				try
				{
					sb.Append(e3util.GetIntStr(spawn.Level));
					sb.Append(' ');
					sb.Append(bodyDesc);
					sb.Append(' ');
					sb.Append(className);
					state.Display_LevelAndClassString = StringPool.Shared.GetOrAdd(sb.AsSpan());
				}
				finally
				{
					sb.Dispose();
				}



				//get my aggro on target
				Decimal percentAggro = MQ.Query<Decimal>("${Target.PctAggro}");



				if (percentAggro > 0) { state.Display_MyAggroPercent = $"{percentAggro}%"; }
				else { state.Display_MyAggroPercent = String.Empty; }

				state.MyAggroPercent = percentAggro;



				Decimal percentAggro2nd = MQ.Query<Decimal>("${Target.SecondaryPctAggro}");

				string PersonOn2ndAggro = MQ.Query<String>("${Target.SecondaryAggroPlayer}");
				if (PersonOn2ndAggro == "NULL") PersonOn2ndAggro = String.Empty;


				if (state.SecondAggroName != PersonOn2ndAggro || state.SecondAggroPercent != percentAggro2nd)
				{
					state.SecondAggroPercent = percentAggro2nd;
					state.SecondAggroName = PersonOn2ndAggro;
					if (percentAggro2nd > 0 && !String.IsNullOrWhiteSpace(PersonOn2ndAggro))
					{
						state.Display_SecondAggroName = $"{PersonOn2ndAggro} : {percentAggro2nd}%";
						state.Display_SecondAggroNameSize = imgui_CalcTextSizeX(state.Display_SecondAggroName);
					}
					else
					{
						state.Display_SecondAggroName = String.Empty;
						state.Display_SecondAggroNameSize = 0;
					}
				}
				state.Display_CurrentNameSize = imgui_CalcTextSizeX(E3.CurrentName);


			}

			// Refresh target buffs on a slower cadence, or immediately on target change
			bool targetChanged = (targetID != state.PreviousTargetID);
			if (targetChanged)
			{
				state.PreviousTargetID = targetID;
				state.TargetBuffLastUpdated = 0;
			}

			if (!e3util.ShouldCheck(ref state.TargetBuffLastUpdated, state.TargetBuffUpdateInterval)) return;

			state.TargetBuffs.Clear();

			Int32 buffCount = MQ.Query<Int32>("${Target.BuffCount}");
			int maxBuffs = e3util.MaxTempBuffs;
			if (buffCount > 0)
			{
				unsafe
				{
					int length;
					byte* p = E3.MQ.GetTargetBuffDataPtr(targetID, out length);
					Int32 counter = 0;
					if (length > 0)
					{

						ReadOnlySpan<byte> data = new ReadOnlySpan<byte>(p, length);
						int dataStartingLength = data.Length;
						bool buffsPopulated = false;
						if (data.Length > 0)
						{
							//lets pull out the if buffs are being populated
							buffsPopulated = MemoryMarshal.Read<Boolean>(data);
							data = data.Slice(1);
						}
						while (data.Length > 0)
						{
							counter++;
							Int32 spellID = MemoryMarshal.Read<Int32>(data);
							data = data.Slice(4);
							Int32 duration = MemoryMarshal.Read<Int32>(data);
							data = data.Slice(4);
							Int32 spellType = MemoryMarshal.Read<Int32>(data);
							data = data.Slice(4);
							Int32 casterNameLength = MemoryMarshal.Read<Int32>(data);
							data = data.Slice(4);

							duration = duration * 6 * 1000;//change to ms

							string CasterName = string.Empty;

							if (casterNameLength > 0)
							{
								unsafe
								{
									fixed (byte* ptostr = data)
									{
										//pull reused strings, without having to allocate them.
										CasterName = StringPool.Shared.GetOrAdd(data.Slice(0, casterNameLength), Encoding.ASCII);
									}
								}
								data = data.Slice(casterNameLength);
							}

							if (spellID < 1) continue; //blank slot, continue to the next spell

							TableRow_BuffInfo buffRow = null;

							if (_targetBuffInfoCache.TryGetValue(spellID, out var tbi))
							{
								buffRow = tbi;
							}
							else
							{
								buffRow = new TableRow_BuffInfo(spellID);
								_targetBuffInfoCache.Add(spellID, buffRow);

								string spellNameQuery = String.Empty;

								ValueStringBuilder sb = new ValueStringBuilder(64);
								try
								{
									sb.Append("${Spell[");
									sb.Append(e3util.GetIntStr(spellID));
									sb.Append("].Name}");

									string buffName = MQ.Query<string>(StringPool.Shared.GetOrAdd(sb.AsSpan()));
									buffRow.Name = buffName;

									sb.Reset();

									sb.Append("${Spell[");
									sb.Append(e3util.GetIntStr(spellID));
									sb.Append("].SpellIcon}");
									Int32 spellIcon = MQ.Query<Int32>(StringPool.Shared.GetOrAdd(sb.AsSpan()));

									buffRow.iconID = spellIcon;
									buffRow.SpellType = spellType;
								}
								finally
								{
									sb.Dispose();
								}

							}
							buffRow.CasterName = CasterName;
							var buffTimeSpan = TimeSpan.FromMilliseconds(duration);//convert from ticks

							string maxDurationQuery = String.Empty;

							ValueStringBuilder sb2 = new ValueStringBuilder();
							try
							{
								sb2.Append("${Spell[");
								sb2.Append(e3util.GetIntStr(spellID));
								sb2.Append("].Duration}");
								maxDurationQuery = StringPool.Shared.GetOrAdd(sb2.AsSpan());
							}
							finally
							{
								sb2.Dispose();
							}
							Int32 maxDuration = MQ.Query<Int32>(maxDurationQuery) * 6 * 1000;

							var buffMaxSpan = TimeSpan.FromMilliseconds(maxDuration);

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
							buffRow.DurationColor = GetBuffDurationSeverityColor(duration);

							if (BuffCheck.BuffInfoCache.ContainsKey(spellID))
							{
								buffRow.Spell = BuffCheck.BuffInfoCache[spellID];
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
								buffRow.DisplayName = buffRow.Name + $" ( {buffRow.Display_Duration} )";
							}
							else
							{
								buffRow.DisplayName = buffRow.Name;
							}
							if (BuffCheck.BuffInfoCache.TryGetValue(spellID, out var spell))
							{
								buffRow.Spell = spell;
							}
							else
							{
								BuffCheck.BuffCacheLookupQueue.TryAdd(spellID, spellID);
							}
							state.TargetBuffs.Add(buffRow);

						}
					}

				}
			}
			if (state.TargetBuffs.Count > 0)
			{
				state.TargetBuffCountString = $"({state.TargetBuffs.Count})";

			}
			else
			{

				state.TargetBuffCountString = String.Empty;
			}
		}
		private static void RenderTargetInfo()
		{

			var state = _state.GetState<State_TargetInfoWindow>();
			var tiState = _state.GetState<State_TargetInfoWindow>();

			// Target Name (con-colored) + detach/reattach
			float widthAvail = imgui_GetContentRegionAvailX();
			var nc = state.TargetNameColor;

			using (var font = IMGUI_Fonts.Aquire())
			{
				font.PushFont(state.SelectedFont);
				font.PushFontSize(state.SelectedFontSize);
				if (!state.HasTarget)
				{
					// No target - render placeholder
					// Center "No Target" text
					float noTargetWidth;


					noTargetWidth = imgui_CalcTextSizeX(state.NoTargetText);


					{
						float windowWidth = imgui_GetWindowWidth();
						float contentCenterX = (windowWidth - noTargetWidth) / 2f;
						if (contentCenterX < 0) contentCenterX = 0;
						imgui_SetCursorPosX(contentCenterX);
						imgui_TextColored(0.5f, 0.5f, 0.5f, 1.0f, tiState.NoTargetText);
						imgui_SameLine(0);
						float availSpace = imgui_GetContentRegionAvailX();
						float buttonWidth = 40;
						float alignX = imgui_GetCursorPosX() + availSpace - buttonWidth;
						imgui_SetCursorPosX(alignX);
						if (imgui_InvisibleButton("##TargetInfoSettingsInvisButton", buttonWidth, 20, (int)ImGuiMouseButton.Right | (int)ImGuiMouseButton.Left))
						{
						}
						using (var nofontSize = IMGUI_Fonts.Aquire())
						{
							nofontSize.PushFont(state.SelectedFont);
							nofontSize.PushFontSize(16);
							using (var popup = ImGUIPopUpContext.Aquire())
							{
								if (popup.BeginPopupContextItem("##TargetInfoSettingsPopup", ImGuiPopupFlags.MouseButtonRight))
								{
									RenderHudWindow_CommonMenuItems(tiState);
									imgui_Separator();
									using (var style = PushStyle.Aquire())
									{
										style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
										if (tiState.Locked)
										{
											if (imgui_MenuItem("UnLock")) tiState.Locked = false;
										}
										else
										{
											if (imgui_MenuItem("Lock")) tiState.Locked = true;
										}

									}

									imgui_Separator();
									using (var style = PushStyle.Aquire())
									{
										style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
										if (tiState.ConColorBorder == 0)
										{
											if (imgui_MenuItem("Con Color: Name Border")) tiState.ConColorBorder = 1;
										}
										else if (tiState.ConColorBorder == 1)
										{
											if (imgui_MenuItem("Con Color: Name+HP Border")) tiState.ConColorBorder = 2;
										}
										else
										{
											if (imgui_MenuItem("Con Color: Text")) tiState.ConColorBorder = 0;
										}
									}

									imgui_Separator();
									using (var style = PushStyle.Aquire())
									{
										style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
										imgui_Text("Alpha");
									}

									string keyForInput = "##TargetInfoWindow_alpha_set";
									imgui_SetNextItemWidth(100);
									if (imgui_InputInt(keyForInput, (int)(tiState.WindowAlpha * 255), 1, 20))
									{
										int updated = imgui_InputInt_Get(keyForInput);
										if (updated > 255) updated = 255;
										if (updated < 0) updated = 0;
										tiState.WindowAlpha = ((float)updated) / 255f;
									}
									using (var style = PushStyle.Aquire())
									{
										style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
										imgui_Text("Font");
									}


									using (var combo = ImGUICombo.Aquire())
									{
										if (combo.BeginCombo("##Select Font for Targetinfo", state.SelectedFont))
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
									keyForInput = "##Select FontSize for Targetinfo";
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
								}
							}
						}

					}

					// Empty HP bar placeholder
					using (var style = PushStyle.Aquire())
					{
						style.PushStyleColor((int)ImGuiCol.PlotHistogram, 0.3f, 0.3f, 0.3f, 0.5f);
						style.PushStyleColor((int)ImGuiCol.FrameBg, 0.2f, 0.2f, 0.2f, 0.5f);
						imgui_ProgressBar(0f, 18, widthAvail, String.Empty);
					}


					// Reserve space for level/class + distance line and buff row to prevent layout shifting
					// Use invisible text to create spacing
					imgui_Text(" ");
					imgui_Text(" ");
					return;
				}

				// Capture underlay start position before rendering target info
				float underlayStartY = imgui_GetCursorScreenPosY();

				imgui_TextColored(1, 0, 0, 1.0f, state.Display_MyAggroPercent);
				imgui_SameLine(0, 0);
				// Center the target name over the HP bar
				float nameWidth = imgui_CalcTextSizeX(state.Display_TargetName); ;

				{
					float windowWidth = imgui_GetWindowWidth();
					float contentCenterX = (windowWidth - nameWidth) / 2f;
					if (contentCenterX < 0) contentCenterX = 0;
					imgui_SetCursorPosX(contentCenterX);
					if (tiState.ConColorBorder > 0)
					{
						imgui_Text(state.Display_TargetName);
					}
					else
					{
						imgui_TextColored(nc.r, nc.g, nc.b, 1.0f, state.Display_TargetName);
					}
					imgui_SameLine(0);
					float availSpace = imgui_GetContentRegionAvailX();
					float buttonWidth = 40;
					float alignX = imgui_GetCursorPosX() + availSpace - buttonWidth;
					imgui_SetCursorPosX(alignX);
					if (imgui_InvisibleButton("##TargetInfoSettingsInvisButton", buttonWidth, 20, (int)ImGuiMouseButton.Right | (int)ImGuiMouseButton.Left))
					{
					}
					using (var nofontSize = IMGUI_Fonts.Aquire())
					{
						nofontSize.PushFont(state.SelectedFont);
						nofontSize.PushFontSize(16);
						using (var popup = ImGUIPopUpContext.Aquire())
						{
							if (popup.BeginPopupContextItem("##TargetInfoSettingsPopup", ImGuiPopupFlags.MouseButtonRight))
							{
								RenderHudWindow_CommonMenuItems(tiState);
								imgui_Separator();
								using (var style = PushStyle.Aquire())
								{
									style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
									if (tiState.Locked)
									{
										if (imgui_MenuItem("UnLock")) tiState.Locked = false;
									}
									else
									{
										if (imgui_MenuItem("Lock")) tiState.Locked = true;
									}

								}

								imgui_Separator();
								using (var style = PushStyle.Aquire())
								{
									style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
									if (tiState.ConColorBorder == 0)
									{
										if (imgui_MenuItem("Con Color: Name Border")) tiState.ConColorBorder = 1;
									}
									else if (tiState.ConColorBorder == 1)
									{
										if (imgui_MenuItem("Con Color: Name+HP Border")) tiState.ConColorBorder = 2;
									}
									else
									{
										if (imgui_MenuItem("Con Color: Text")) tiState.ConColorBorder = 0;
									}
								}

								imgui_Separator();
								using (var style = PushStyle.Aquire())
								{
									style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
									imgui_Text("Alpha");
								}

								string keyForInput = "##TargetInfoWindow_alpha_set";
								imgui_SetNextItemWidth(100);
								if (imgui_InputInt(keyForInput, (int)(tiState.WindowAlpha * 255), 1, 20))
								{
									int updated = imgui_InputInt_Get(keyForInput);
									if (updated > 255) updated = 255;
									if (updated < 0) updated = 0;
									tiState.WindowAlpha = ((float)updated) / 255f;
								}
								using (var style = PushStyle.Aquire())
								{
									style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
									imgui_Text("Font");
								}


								using (var combo = ImGUICombo.Aquire())
								{
									if (combo.BeginCombo("##Select Font for Targetinfo", state.SelectedFont))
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
								keyForInput = "##Select FontSize for Targetinfo";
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
									imgui_Text("Icon Size");

								}
								imgui_SetNextItemWidth(100);
								if (imgui_InputInt("##TargetWindow_icon_set", state.IconSize, 1, 20))
								{
									int updated = imgui_InputInt_Get("##TargetWindow_icon_set");

									if (updated > 100)
									{
										updated = 100;

									}
									if (updated < 10)
									{
										updated = 10;

									}
									state.IconSize = updated;
								}
							}
						}
					}
				}

				// Draw con color border around name only (mode 1)
				if (tiState.ConColorBorder == 1 && state.HasTarget)
				{
					float pad = 4f;
					float borderTop = underlayStartY - pad;
					float borderEndY = imgui_GetCursorScreenPosY();
					float borderX = imgui_GetWindowPosX() + pad;
					float borderW = imgui_GetWindowWidth() - (pad * 2);

					float t = 2f;
					uint borderColor = GetColor(nc.r, nc.g, nc.b, 0.8f);

					imgui_GetWindowDrawList_AddRect(borderX, borderTop, borderX + borderW - 1, borderEndY, borderColor, 0f, 0, 2f);

				}

				// Target HP% progress bar
				if (tiState.ConColorBorder > 0 && state.HasTarget)
				{
					imgui_SetCursorPosY(imgui_GetCursorPosY() + 4);
				}

				using (var style = PushStyle.Aquire())
				{
					style.PushStyleColor((int)ImGuiCol.PlotHistogram, 0.8f, 0.15f, 0.15f, 0.9f);
					style.PushStyleColor((int)ImGuiCol.FrameBg, 0.2f, 0.2f, 0.2f, 0.5f);
					imgui_ProgressBar((float)state.TargetHP / 100f, state.SelectedFontSize, widthAvail, PercentString(state.TargetHP));
				}

				// Draw con color border around name + HP bar (mode 2)
				if (tiState.ConColorBorder == 2 && state.HasTarget)
				{
					float pad = 4f;
					float borderTop = underlayStartY - pad;
					float borderEndY = imgui_GetCursorScreenPosY();
					float borderX = imgui_GetWindowPosX() + pad;
					float borderW = imgui_GetWindowWidth() - (pad * 2);
					float t = 2f;
					uint borderColor = GetColor(nc.r, nc.g, nc.b, 0.8f);


					imgui_GetWindowDrawList_AddRect(borderX, borderTop, borderX + borderW - 1, borderEndY, borderColor, 0f, 0, 2f);

					//imgui_GetWindowDrawList_AddRectFilled(borderX, borderTop, borderX + borderW, borderTop + t, borderColor);
					//imgui_GetWindowDrawList_AddRectFilled(borderX, borderEndY - t, borderX + borderW, borderEndY, borderColor);
					//imgui_GetWindowDrawList_AddRectFilled(borderX, borderTop, borderX + t, borderEndY, borderColor);
					//imgui_GetWindowDrawList_AddRectFilled(borderX + borderW - t, borderTop, borderX + borderW, borderEndY, borderColor);
				}


				// Level & Class (left) + Distance (right)
				if (tiState.ConColorBorder == 2 && state.HasTarget)
				{
					imgui_SetCursorPosY(imgui_GetCursorPosY() + 4);
				}
				string leftText = state.Display_LevelAndClassString;
				imgui_Text(leftText);

				if (!String.IsNullOrEmpty(state.Display_SecondAggroName))
				{
					imgui_SameLine(0, 0);
					float windowWidth = imgui_GetWindowWidth();
					float contentCenterX = (windowWidth - state.Display_SecondAggroNameSize) / 2f;
					if (contentCenterX < 0) contentCenterX = 0;
					imgui_SetCursorPosX(contentCenterX);
					imgui_TextColored(1, 0, 0, 1.0f, state.Display_SecondAggroName);

				}

				if (state.TargetDistance > 0)
				{
					string distText = state.TargetDistanceString;
					float distTextWidth = imgui_CalcTextSizeX(distText);
					float rightAlignX = widthAvail - distTextWidth;
					if (rightAlignX > imgui_CalcTextSizeX(leftText) + 10)
					{
						imgui_SameLine(rightAlignX);
					}
					else
					{
						imgui_SameLine(0);
						imgui_Text("  ");
						imgui_SameLine(0);
					}
					var dc = state.TargetDistanceColor;
					imgui_TextColored(dc.r, dc.g, dc.b, 1.0f, distText);
				}

				// Target Buff Icons
				if (state.TargetBuffs.Count > 0)
				{
					int iconSize = state.IconSize;
					int iconsPerRow = Math.Max(1, (int)widthAvail / (iconSize + 2));

					for (int i = 0; i <= state.TargetBuffs.Count; i++)
					{


						if (i == state.TargetBuffs.Count)
						{
							//we are on the last value, put the count and kickout
							if (!String.IsNullOrEmpty(state.TargetBuffCountString))
							{
								if (i > 0 && (i % iconsPerRow) != 0)
								{
									imgui_SameLine(0, 2);
								}
								using (var targetbuffFont = IMGUI_Fonts.Aquire())
								{
									targetbuffFont.PushFont(state.SelectedFont);
									targetbuffFont.PushFontSize(state.IconSize);
									imgui_Text(state.TargetBuffCountString);
								}

							}
							continue;
						}
						if (i > 0 && (i % iconsPerRow) != 0)
						{
							imgui_SameLine(0, 2);
						}
						float iconX = imgui_GetCursorScreenPosX();
						float iconY = imgui_GetCursorScreenPosY();
						imgui_DrawSpellIconBySpellID(state.TargetBuffs[i].SpellID, iconSize);

						// Draw buff/debuff border: blue for buffs, red for debuffs
						{
							float bt = 1f;
							uint iconBorderColor = state.TargetBuffs[i].SpellType == 0
								? GetColor(255, 50, 50, 200)   // red for debuffs
								: GetColor(50, 100, 255, 200);  // blue for buffs
							imgui_GetWindowDrawList_AddRectFilled(iconX, iconY, iconX + iconSize, iconY + bt, iconBorderColor);
							imgui_GetWindowDrawList_AddRectFilled(iconX, iconY + iconSize - bt, iconX + iconSize, iconY + iconSize, iconBorderColor);
							imgui_GetWindowDrawList_AddRectFilled(iconX, iconY, iconX + bt, iconY + iconSize, iconBorderColor);
							imgui_GetWindowDrawList_AddRectFilled(iconX + iconSize - bt, iconY, iconX + iconSize, iconY + iconSize, iconBorderColor);
						}
						if (imgui_IsItemClicked((int)ImGuiMouseButton.Left))
						{
							var si_state = _state.GetState<State_SpellInfoWindow>();
							si_state.SpellInfo_Show = true;
							si_state.SpellInfo_Data = state.TargetBuffs[i].Spell;

						}
						if (imgui_IsItemHovered())
						{
							using (var tooltip = ImGUIToolTip.Aquire())
							{

								imgui_Text($"Spell: {state.TargetBuffs[i].Name}");
								imgui_Text($"SpellID: {state.TargetBuffs[i].SpellID}");
								imgui_Text($"Duration: {state.TargetBuffs[i].HoverOver_Display_Duration}");
								imgui_Text($"Caster: {state.TargetBuffs[i].CasterName}");
								if (state.TargetBuffs[i].Spell != null && state.TargetBuffs[i].Spell.SpellEffects.Count > 0)
								{
									imgui_Separator();
									foreach (var effect in state.TargetBuffs[i].Spell.SpellEffects)
									{
										if (!string.IsNullOrWhiteSpace(effect))
										{
											imgui_Text(effect);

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
