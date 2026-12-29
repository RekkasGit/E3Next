using CommunityToolkit.HighPerformance.Buffers;
using E3Core.Data;
using E3Core.Processors;
using E3Core.Utility;
using Google.Protobuf;
using MonoCore;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;
using static MonoCore.E3ImGUI;

namespace E3Core.UI.Windows.Hud
{
	public static partial class HudHubWindow
	{
		private static bool _windowInitialized = false;
		private static bool _imguiContextReady = false;
		// How long a hub window with no update interval of its own keeps its drawing under HSMono (RegisterWindow).
		private const int DefaultKeepMs = 250;

		private static IMQ MQ = E3.MQ;
		private static ISpawns _spawns = E3.Spawns;

		public static HudHubWindowStates _state = new HudHubWindowStates();
		public static Random rand = new Random();

		private const string IMGUI_SETTINGS_PLAYERINFO_ID = MaterialFont.settings + "##playerinfo_settings";
		private const string IMGUI_SETTINGS_TARGETINFO_ID = MaterialFont.settings + "##targetinfo_settings";

		private static string IMGUI_TABLE_GROUP_ID = $"E3HubGroupTable-{E3.CurrentName}-{E3.CurrentClass}-{E3.ServerName}";



		private static float EaseInOutQuad(float t)
		{
			return (float)(t < 0.5f ? 2.0f * t * t : 1.0f - Math.Pow(-2.0f * t + 2.0f, 2.0f) / 2.0f);
		}
		private static float GetBlinkingFactor(float blinkSpeed = 3.0f)
		{
			// 1. Calculate a blinking factor (0.0 to 1.0) using a sine wave
			return (float)(Math.Sin(((float)(Core.StopWatch.ElapsedMilliseconds / 1000)) * blinkSpeed) + 1.0f) * 0.5f;
		}
		//don't copy the structs, just get a reference pointer
		private static void GetBlinkLerpColor(float[] bg_color, float[] blink_color, float blinkFactor, float[] result)
		{
			result[0] = bg_color[0] + (blink_color[0] - bg_color[0]) * blinkFactor;
			result[1] = bg_color[1] + (blink_color[1] - bg_color[1]) * blinkFactor;
			result[2] = bg_color[2] + (blink_color[2] - bg_color[2]) * blinkFactor;
		}
		private static readonly (double MinDist, double MaxDist, float R, float G, float B)[] _distanceSeverity = new[]
		{
			(0d, 100d,  0.25f, 0.85f, 0.25f),
			(100d, 200d,0.6f, 0.9f, 0.6f),
			(200d, 300d, 0.95f, 0.85f, 0.35f),
			(300d, 400d, 1.0f, 0.7f, 0.2f),
			(400d, 500d, 1.0f, 0.35f, 0.2f),
			(500d, double.MaxValue, 1.0f, 0.05f, 0.05f)
		};
		private static readonly (double MinAggro, double MaxAggro, float R, float G, float B)[] _aggroSeverity = new[]
		{
			(0d, 10,  0.25f, 0.85f, 0.25f),
			(10d, 20d,0.6f, 0.9f, 0.6f),
			(20d, 40, 0.95f, 0.85f, 0.35f),
			(40d, 60d, 1.0f, 0.7f, 0.2f),
			(60d, 70d, 1.0f, 0.35f, 0.2f),
			(00d, double.MaxValue, 1.0f, 0.05f, 0.05f)
		};
		private static readonly (double MaxValue, double MinValue, float R, float G, float B)[] _resourceSeverity = new[]
		{
			(200d, 90d,  0.25f, 0.85f, 0.25f),
			(90d, 80d,0.6f, 0.9f, 0.6f),
			(80d, 60d, 0.95f, 0.85f, 0.35f),
			(60d, 50d, 1.0f, 0.7f, 0.2f),
			(50d, 30d, 1.0f, 0.35f, 0.2f),
			(30d, 0, 1.0f, 0.05f, 0.05f)
		};
		private static readonly (double MaxValue, double MinValue, float R, float G, float B)[] _buffDurationSeverity = new[]
		{
			(double.MaxValue, 600000d,  0.25f, 0.85f, 0.25f),
			(600000d, 300000d, 0.95f, 0.85f, 0.35f),
			(300000d, 160000d, 1.0f, 0.7f, 0.2f),
			(160000d, 85000d, 1.0f, 0.35f, 0.2f),
			(85000d, 0, 1.0f, 0.05f, 0.05f)
		};
		[SubSystemInit]
		public static void Init()
		{
			if (Debugger.IsAttached) return;
			if (Core._MQ2MonoVersion < 0.41m) return;

			var partyState = _state.GetState<State_PartyWindow>();
			var buttonState = _state.GetState<State_HotbuttonsWindow>();
			var playerState = _state.GetState<State_PlayerInfoWindow>();
			var targetState = _state.GetState<State_TargetInfoWindow>();
			var buffState = _state.GetState<State_BuffWindow>();
			var songState = _state.GetState<State_SongWindow>();
			var petState = _state.GetState<State_PetBuffWindow>();
			var xtargetState = _state.GetState<State_XTargetWindow>();
			var peerAAState = _state.GetState<State_PeerAAWindow>();
			var spellInfoState = _state.GetState<State_SpellInfoWindow>();

			// Each kept (under HSMono) for as long as its data goes unread: the state's own update interval, the
			// shortest where it reads two kinds; DefaultKeepMs for a window with none of its own.
			E3ImGUI.RegisterWindow(partyState.WindowName, RenderPartyWindow, (int)partyState.LastUpdateInterval);
			E3ImGUI.RegisterWindow(buttonState.WindowName, RenderButtonsWindow, DefaultKeepMs);
			E3ImGUI.RegisterWindow(playerState.WindowName, RenderPlayerWindow,
				(int)Math.Min(playerState.CastUpdateInterval, playerState.PlayerInfoUpdateInterval));
			E3ImGUI.RegisterWindow(targetState.WindowName, RenderTargetWindow,
				(int)Math.Min(targetState.TargetInfoUpdateInterval, targetState.TargetBuffUpdateInterval));
			E3ImGUI.RegisterWindow(buffState.WindowName, RenderBuffWindow, (int)buffState.LastUpdateInterval);
			E3ImGUI.RegisterWindow(songState.WindowName, RenderSongWindow, DefaultKeepMs);
			E3ImGUI.RegisterWindow(petState.WindowName, RenderPetWindow, (int)petState.LastUpdateInterval);
			E3ImGUI.RegisterWindow(xtargetState.WindowName, RenderXTargetInfo, (int)xtargetState.LastUpdateInterval);
			E3ImGUI.RegisterWindow(peerAAState.WindowName, RenderPeerAAWindow_Standalone, (int)peerAAState.UpdateInterval);
			E3ImGUI.RegisterWindow(spellInfoState.WindowName, RenderSpellInfo_Standalone, DefaultKeepMs);

			RegisterToggleCommand("/e3hud_party", partyState, "toggle the party window");
			RegisterToggleCommand("/e3hud_buttons", buttonState, "toggle the hot buttons window");
			RegisterToggleCommand("/e3hud_player", playerState, "toggle the player info window");
			RegisterToggleCommand("/e3hud_target", targetState, "toggle the target info window");
			RegisterToggleCommand("/e3hud_buffs", buffState, "toggle the buff window");
			RegisterToggleCommand("/e3hud_songs", songState, "toggle the song window");
			RegisterToggleCommand("/e3hud_pet", petState, "toggle the pet buff window");
			RegisterToggleCommand("/e3hud_xtarget", xtargetState, "toggle the xtarget window");

			EventProcessor.RegisterCommand("/e3hud_fade", (x) =>
			{
				if (!CheckHudVersion()) return;
				HudIdleFade.FadeCommand(x.args);
			}, "idle fading of the hud windows: on, off, or neither to switch");

			EventProcessor.RegisterCommand("/e3hud_all", (x) =>
			{
				if (!CheckHudVersion()) return;
				ShowGenericWindow(partyState, true);
				ShowGenericWindow(buttonState, true);
				ShowGenericWindow(playerState, true);
				ShowGenericWindow(targetState, true);
				ShowGenericWindow(buffState, true);
				ShowGenericWindow(songState, true);
				ShowGenericWindow(petState, true);
				ShowGenericWindow(xtargetState, true);
			}, "turn on every hud window");
		}
		private static bool CheckHudVersion()
		{
			if (Core._MQ2MonoVersion < 0.422m)
			{
				MQ.Write("This requires MQ2Mono 0.421 or greater");
				return false;
			}
			return true;
		}
		private static void RegisterToggleCommand(string command, State_BaseWindow state, string description)
		{
			EventProcessor.RegisterCommand(command, (x) =>
			{
				if (!CheckHudVersion()) return;
				ToggleGenericWindow(state);
			}, description);
		}
		public static void ToggleGenericWindow(State_BaseWindow state)
		{
			ShowGenericWindow(state, !state.Show);
		}
		public static void ShowGenericWindow(State_BaseWindow state, bool show)
		{
			try
			{
				state.Show = show;
				imgui_Begin_OpenFlagSet(state.WindowName, state.Show);
				_imguiContextReady = true;
			}
			catch (Exception ex)
			{
				E3.Log.Write($"Hud window error: {ex.Message}", Logging.LogLevels.Error);
				_imguiContextReady = false;
			}
		}
		/// <summary>
		/// Shared frame for the hud windows: refreshes the window's data, opens the window and shows a Save
		/// button while its settings have unsaved changes. firstUseX/Y stagger the windows on a new character
		/// so /e3hud_all does not stack them in one spot; ImGui's saved position wins after that.
		/// </summary>
		private static void RenderHudWindow(State_BaseWindow state, float alpha, bool locked, Action refresh, Action body, float firstUseX, float firstUseY, float firstUseWidth, float firstUseHeight)
		{
			if (!_imguiContextReady) return;
			if (!state.Show) return;
			try
			{
				HudIdleFade.RefreshConditions();
				using (MQ.GetDelayLock())
				{
					refresh?.Invoke();

					imgui_SetNextWindowPos(firstUseX, firstUseY, (int)ImGuiCond.FirstUseEver, 0, 0);
					imgui_SetNextWindowSizeWithCond(firstUseWidth, firstUseHeight, (int)ImGuiCond.FirstUseEver);
					var fade = HudIdleFade.For(state.WindowName);
					using (fade.Begin(state.UseIdleFade, state.GetIdleChangeKey()))
					using (var window = ImGUIWindow.Aquire())
					{
						imgui_SetNextWindowBgAlpha(alpha * fade.Opacity);
						int flags = (int)ImGuiWindowFlags.ImGuiWindowFlags_NoCollapse | (int)ImGuiWindowFlags.ImGuiWindowFlags_NoTitleBar;
						if (locked) flags |= (int)ImGuiWindowFlags.ImGuiWindowFlags_NoMove;

						if (window.Begin(state.WindowName, flags))
						{
							fade.CheckHover();
							if (state.IsDirty)
							{
								if (imgui_Button($"Save##{state.WindowName}_save"))
								{
									state.IsDirty = false;
									E3.CharacterSettings.SaveData();
								}
							}
							body.Invoke();
						}
					}
				}
			}
			catch (Exception ex)
			{
				// Message only: building a stack trace inside MQ2Mono/HSMono can lock up E3.
				MQ.WriteDelayed($"Error in UI thread, {state.WindowName}: {ex.Message}");
			}
		}
		/// <summary>
		/// The items every hud window puts first in its right-click settings menu: "Close" and idle fading.
		/// </summary>
		private static void RenderHudWindow_CommonMenuItems(State_BaseWindow state)
		{
			if (imgui_MenuItem("Close"))
			{
				ShowGenericWindow(state, false);
			}
			bool useIdleFade = HudIdleFade.RenderMenuItem(state.WindowName, state.UseIdleFade);
			if (useIdleFade != state.UseIdleFade) state.UseIdleFade = useIdleFade;
		}
		private static void RenderPeerAAWindow_Standalone()
		{
			if (!_imguiContextReady) return;
			var peerAAState = _state.GetState<State_PeerAAWindow>();
			if (!peerAAState.Show) return;
			// Peer AA has a title bar with a close button; keep Show in step when it is closed that way.
			if (!imgui_Begin_OpenFlagGet(peerAAState.WindowName))
			{
				peerAAState.Show = false;
				return;
			}
			try
			{
				using (MQ.GetDelayLock())
				{
					imgui_SetNextWindowSizeWithCond(400, 300, (int)ImGuiCond.FirstUseEver);
					using (var window = ImGUIWindow.Aquire())
					{
						imgui_SetNextWindowBgAlpha(peerAAState.WindowAlpha);
						if (window.Begin(peerAAState.WindowName, (int)ImGuiWindowFlags.ImGuiWindowFlags_NoCollapse))
						{
							RenderPeerAAWindow();
						}
					}
				}
			}
			catch (Exception ex)
			{
				MQ.WriteDelayed($"Error in UI thread, {peerAAState.WindowName}: {ex.Message}");
			}
		}
		private static void RenderSpellInfo_Standalone()
		{
			if (!_imguiContextReady) return;
			try
			{
				using (MQ.GetDelayLock())
				{
					RenderSpellInfo();
				}
			}
			catch (Exception ex)
			{
				MQ.WriteDelayed($"Error in UI thread, spell info: {ex.Message}");
			}
		}

		private static (float r, float g, float b, float a) GetAggroSeverityColor(double aggro)
		{

			foreach (var band in _aggroSeverity)
			{
				if (aggro >= band.MinAggro && aggro < band.MaxAggro)
				{
					return (band.R, band.G, band.B, 1);
				}
			}

			return (0.9f, 0.9f, 0.9f, 1);
		}
		private static (float r, float g, float b, float a) GetDistanceSeverityColor(double distance)
		{

			foreach (var band in _distanceSeverity)
			{
				if (distance >= band.MinDist && distance < band.MaxDist)
				{
					return (band.R, band.G, band.B, 1);
				}
			}

			return (0.9f, 0.9f, 0.9f, 1);
		}
		private static (float r, float g, float b, float a) GetResourceSeverityColor(double resourceValue)
		{

			foreach (var band in _resourceSeverity)
			{
				if (resourceValue <= band.MaxValue && resourceValue > band.MinValue)
				{
					return (band.R, band.G, band.B, 1);
				}
			}

			return (0.9f, 0.9f, 0.9f, 1);
		}
		private static (float r, float g, float b, float a) GetBuffDurationSeverityColor(double duration)
		{

			foreach (var band in _buffDurationSeverity)
			{
				if (duration <= band.MaxValue && duration > band.MinValue)
				{
					return (band.R, band.G, band.B, 1);
				}
			}

			return (0.9f, 0.9f, 0.9f, 1);
		}
		private static (float r, float g, float b, float a) GetConColorRGB(int conColorID)
		{
			switch (conColorID)
			{
				case 0x06: return (0.50f, 0.50f, 0.50f, 1); // GREY
				case 0x02: return (0.10f, 0.85f, 0.10f, 1); // GREEN
				case 0x12: return (0.40f, 0.70f, 1.00f, 1); // LIGHT BLUE
				case 0x04: return (0.20f, 0.40f, 1.00f, 1); // BLUE
				case 0x0a: return (0.95f, 0.95f, 0.95f, 1); // WHITE
				case 0x0f: return (0.95f, 0.85f, 0.10f, 1); // YELLOW
				case 0x0d: return (1.00f, 0.15f, 0.15f, 1); // RED
				default: return (0.90f, 0.90f, 0.90f, 1);
			}
		}

		static Task UpdateTask;

		static string _exceptionMessage = String.Empty;

		private static List<TableRow_BuffInfo> RefreshBuffInfo_ParseProtoBuffData(string s)
		{
			List<TableRow_BuffInfo> returnValue = new List<TableRow_BuffInfo>();
			BuffDataList bufflist = new BuffDataList();
			bufflist.MergeFrom(ByteString.FromBase64(s));
			foreach (var buff in bufflist.Data)
			{

				Int32 spellid = 0;
				Int32 duration = 0;
				Int32 hitcount = 0;
				Int32 spelltypeid = 0;
				Int32 bufftype = 0;
				Int32 counterType = -1;
				Int32 counterNumber = -1;

				spellid = buff.SpellID;
				duration = buff.Duration;
				hitcount = buff.Hitcount;
				spelltypeid = buff.SpellTypeID;
				bufftype = buff.BuffType;
				counterType = buff.CounterType;
				counterNumber = buff.CounterNumber;

				TableRow_BuffInfo buffRow = null;

				if (_personalBuffInfoCache.TryGetValue(spellid, out var tbi))
				{
					buffRow = tbi;
				}
				else
				{
					buffRow = new TableRow_BuffInfo(spellid);
					_personalBuffInfoCache.Add(spellid, buffRow);
				}


				buffRow.SpellID = spellid;
				buffRow.Duration = duration;
				var buffTimeSpan = TimeSpan.FromMilliseconds(duration);
				buffRow.Display_Duration = buffTimeSpan.ToString("h'h 'm'm 's's'");
				buffRow.DurationColor = GetBuffDurationSeverityColor(duration);
				buffRow.SpellType = (Int32)spelltypeid;
				buffRow.BuffType = bufftype;
				buffRow.CounterTypeID = counterType;
				buffRow.CounterNumberValue = counterNumber;
				//check if spellid exists
				if (hitcount > 0)
				{
					buffRow.HitCount = hitcount.ToString();
				}
				else
				{
					buffRow.HitCount = String.Empty;
				}

				returnValue.Add(buffRow);
			}

			return returnValue;
		}

		private static List<TableRow_BuffInfo> RefreshBuffInfo_ParseBuffData(ArraySegment<char> input, Dictionary<int, TableRow_BuffInfo> infoCache)
		{
			ReadOnlySpan<char> s = input;

			int start = 0;
			int end = 0;
			char delim = ':';
			Int32 spellid = 0;
			Int32 duration = 0;
			Int32 hitcount = 0;
			Int32 spelltypeid = 0;
			Int32 bufftype = 0;
			Int32 counterType = -1;
			Int32 counterNumber = -1;
			List<Int64> tempBuffer = new List<Int64>();
			List<TableRow_BuffInfo> dataInfo = new List<TableRow_BuffInfo>();
			foreach (char x in s)
			{
				if (x == delim || end == s.Length - 1)
				{
					if (end == s.Length - 1 && x != delim)
						end++;
					//number,number
					tempBuffer.Clear();
					ReadOnlySpan<char> tstring = s.Slice(start, end - start);
					e3util.StringsToNumbers(tstring, ',', tempBuffer);
					spellid = (Int32)tempBuffer[0];

					duration = (int)tempBuffer[1];
					hitcount = (int)tempBuffer[2];
					spelltypeid = (int)tempBuffer[3];
					bufftype = (int)tempBuffer[4];
					counterType = (int)tempBuffer[5];
					counterNumber = (int)tempBuffer[6];
					TableRow_BuffInfo buffRow = null;

					if (infoCache.TryGetValue(spellid, out var tbi))
					{
						buffRow = tbi;
					}
					else
					{
						buffRow = new TableRow_BuffInfo(spellid);
						infoCache.Add(spellid, buffRow);
					}
					buffRow.BuffType = bufftype;
					buffRow.CounterNumberValue = counterNumber;
					buffRow.SpellID = spellid;
					buffRow.BuffType = bufftype;
					buffRow.CounterTypeID = counterType;
					buffRow.CounterNumberValue = counterNumber;
					buffRow.Duration = duration;
					buffRow.SpellType = (Int32)spelltypeid;
					if (hitcount > 0)
					{
						buffRow.HitCount = hitcount.ToString();
					}
					else
					{
						buffRow.HitCount = String.Empty;
					}
					dataInfo.Add(buffRow);
					start = end + 1;
				}
				end++;
			}
			return dataInfo;
		}

		private static void RenderSpellInfo_SpellInfo(Data.Spell spell)
		{
			imgui_Text($"Spell:{spell.SpellName}");
			imgui_Text($"SpellID:{spell.SpellID}");

			imgui_Separator();
			foreach (var item in spell.SpellEffects)
			{
				imgui_Text(item);
			}

			foreach (var subspell in spell.SubSpells)
			{
				imgui_Text("=======");
				imgui_Text("");
				RenderSpellInfo_SpellInfo(subspell);
			}

		}
		private static void RenderSpellInfo_SpellInfo_Clipboard(StringBuilder sb, Data.Spell spell)
		{
			sb.AppendLine($"Spell:{spell.SpellName}");
			sb.AppendLine($"SpellID:{spell.SpellID}");

			sb.AppendLine();
			foreach (var item in spell.SpellEffects)
			{
				sb.AppendLine(item);
			}

			foreach (var subspell in spell.SubSpells)
			{
				sb.AppendLine("=======");
				sb.AppendLine("");
				RenderSpellInfo_SpellInfo_Clipboard(sb, subspell);
			}

		}
		private static void RenderSpellInfo()
		{

			var state = _state.GetState<State_SpellInfoWindow>();

			if (state.SpellInfo_Show && state.SpellInfo_Data != null)
			{

				using (var window = ImGUIWindow.Aquire())
				{
					int flags = (int)ImGuiWindowFlags.ImGuiWindowFlags_NoTitleBar;

					if (window.Begin(state.WindowName, flags))
					{
						RenderSpellInfo_SpellInfo(state.SpellInfo_Data);

						if (imgui_Button("Close"))
						{
							state.SpellInfo_Show = false;
						}
						imgui_SameLine();
						if (imgui_Button("Copy"))
						{
							StringBuilder sb = new StringBuilder();
							RenderSpellInfo_SpellInfo_Clipboard(sb, state.SpellInfo_Data);
							imgui_SetClipboardText(sb.ToString());
						}
					}
				}



			}

		}
		private static void RenderBuffListView(List<TableRow_BuffInfo> buffList, string tableName, int iconSize, double fadeRatio, Int32 fadeTimeInMS, Dictionary<Int32, Int64> newBuffsTimeStamps, string selectedFont, bool showProgressBars, float windowAlpha, Int32 selectedFontSize)
		{
			var hubState = _state.GetState<State_PartyWindow>();
			int tableFlags = (int)(ImGuiTableFlags.ImGuiTableFlags_Borders | ImGuiTableFlags.ImGuiTableFlags_SizingStretchProp);
			var state = _state.GetState<State_BuffWindow>();
			//using(var font = IMGUI_Fonts.Aquire())
			{
				//font.PushFont(selectedFont);
				//font.PushFontSize(selectedFontSize);
				//remove padding between rows
				using (var stylevar = PushStyle.Aquire())
				{
					stylevar.PushStyleVarVec2((int)ImGuiStyleVar.CellPadding, 0, 0);
					using (var table = ImGUITable.Aquire())
					{
						if (table.BeginTable(tableName, 2, tableFlags, 0f, 0))
						{
							imgui_TableSetupColumn("Icon", (int)ImGuiTableColumnFlags.ImGuiTableColumnFlags_WidthFixed, selectedFontSize + 8);
							imgui_TableSetupColumn_Default("Name");

							using (var igFont = IMGUI_Fonts.Aquire())
							{
								igFont.PushFont(selectedFont);
								igFont.PushFontSize(selectedFontSize);
								foreach (var stats in buffList)
								{

									imgui_TableNextRow();
									imgui_TableSetColumnIndex(0);

									int smallIconSize = selectedFontSize;
									imgui_DrawSpellIconByIconIndex(stats.iconID, smallIconSize);
									imgui_TableSetColumnIndex(1);

									// Yellow text for buffs expiring soon (< 5 minutes)
									bool expiringSoon = stats.Duration > 0 && stats.Duration < 300000;

									float textPosX, textPosY;

									if (showProgressBars)
									{

										using (var style = PushStyle.Aquire())
										{
											bool show_alternate = (int)(((float)Core.StopWatch.ElapsedMilliseconds / 1000f) * 1.0f) % 2 == 0;
											if (stats.Duration < 30000 && stats.Duration > -1 && show_alternate && stats.BuffType != 1) //if not a song
											{
												style.PushStyleColor((int)ImGuiCol.FrameBg, state.RGBA_ListView_ProgressBarBlinkColor[0], state.RGBA_ListView_ProgressBarBlinkColor[0], state.RGBA_ListView_ProgressBarBlinkColor[0], windowAlpha);
											}
											else
											{
												style.PushStyleColor((int)ImGuiCol.FrameBg, state.BuffListView_ProgressBGColor[0], state.BuffListView_ProgressBGColor[1], state.BuffListView_ProgressBGColor[2], windowAlpha);


											}
											//style.PushStyleColor((int)ImGuiCol.PlotHistogram, state.RGBA_ListView_ProgressBarColor[0], state.RGBA_ListView_ProgressBarColor[1], state.RGBA_ListView_ProgressBarColor[2], state.RGBA_ListView_ProgressBarColor[3]);



											float widthOfColumn = imgui_GetContentRegionAvailX();
											float progress = (float)stats.Duration / (float)stats.MaxDuration_Value;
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
										textPosY = barPos[1] + (barSize[1] - selectedFontSize) * 0.5f;
									}
									else
									{
										textPosX = imgui_GetCursorScreenPosX();
										textPosY = imgui_GetCursorScreenPosY();
									}
									imgui_GetWindowDrawList_AddText(textPosX, textPosY, GetColor(state.RGBA_ListView_NameColor[0], state.RGBA_ListView_NameColor[1], state.RGBA_ListView_NameColor[2], state.RGBA_ListView_NameColor[3]), stats.DisplayName);

									if (expiringSoon)
									{
										using (var style = PushStyle.Aquire())
										{
											style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
											// Draw small inline icon + name (MQ2Switcher style)
											imgui_SameLine(0, 4);
											bool selected = false;
											string selectableKey = String.Empty;

											ValueStringBuilder sb = new ValueStringBuilder(64);
											try
											{
												sb.Append("##RemoveSpell_");
												sb.Append(e3util.GetIntStr(stats.SpellID));
												sb.Append(")");
												selectableKey = StringPool.Shared.GetOrAdd(sb.AsSpan());
											}
											finally
											{
												sb.Dispose();
											}
											if (imgui_Selectable_WithFlags(selectableKey, selected, (int)ImGuiSelectableFlags.ImGuiSelectableFlags_SpanAllColumns))
											{
												// Left-click: remove buff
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


										}

									}
									else
									{
										imgui_SameLine(0, 4);
										bool selected = false;
										string selectableKey = String.Empty;
										ValueStringBuilder sb = new ValueStringBuilder(64);
										try
										{
											sb.Append("##RemoveSpell_");
											sb.Append(e3util.GetIntStr(stats.SpellID));
											selectableKey = StringPool.Shared.GetOrAdd(sb.AsSpan());
										}
										finally
										{
											sb.Dispose();
										}

										if (imgui_Selectable_WithFlags(selectableKey, selected, (int)ImGuiSelectableFlags.ImGuiSelectableFlags_SpanAllColumns))
										{
											// Left-click: remove buff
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
									}
									if (imgui_IsItemHovered())
									{
										using (var tooltip = ImGUIToolTip.Aquire())
										{
											imgui_Text($"Spell: {stats.Name}");
											imgui_Text($"SpellID: {stats.SpellID}");
											imgui_Text($"Duration: {stats.HoverOver_Display_Duration}");
											if (!String.IsNullOrWhiteSpace(stats.CounterType))
											{
												imgui_Text($"CounterType: {stats.CounterType}");
												imgui_Text($"CounterNumber: {stats.Display_CounterNumber}");
											}
											if (stats.Spell != null && stats.Spell.SpellEffects.Count > 0)
											{
												imgui_Separator();
												foreach (var effect in stats.Spell.SpellEffects)
												{
													if (!string.IsNullOrWhiteSpace(effect))
														imgui_Text(effect);
												}
											}
										}
									}

									// Right-click context menu
									using (var popup = ImGUIPopUpContext.Aquire())
									{
										string selectableKey = String.Empty;

										//get the hash of the table name and store it in the
										//upper parts of the int64, and put the spell id in the lower parts
										int tableHash = tableName.GetHashCode();
										Int64 keyToUse = (long)tableHash << 32;
										keyToUse |= (Int64)(uint)stats.SpellID;
										ValueStringBuilder sb = new ValueStringBuilder(128);
										try
										{
											sb.Append(tableName);
											sb.Append("_Context_");
											sb.Append(e3util.GetIntStr(stats.SpellID));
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
												imgui_Text(stats.Name);
												imgui_Separator();
												if (imgui_MenuItem("Drop buff"))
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
												if (imgui_MenuItem("Drop buff from group"))
												{
													E3ImGUI.MQCommandQueue.Enqueue($"/removebuff {stats.Name}");
													E3.Bots.BroadcastCommandToGroup($"/removebuff {stats.Name}");
												}
												if (imgui_MenuItem("Drop buff from everyone"))
												{
													E3ImGUI.MQCommandQueue.Enqueue($"/removebuff {stats.Name}");
													E3.Bots.BroadcastCommand($"/removebuff {stats.Name}");
												}
											}

											imgui_Separator();
											imgui_Text("Name color picker");
											imgui_SetNextItemWidth(150.0f);
											if (imgui_ColorPicker4_Float("##BuffListView_NameColorPicker", state.RGBA_ListView_NameColor[0], state.RGBA_ListView_NameColor[1], state.RGBA_ListView_NameColor[2], state.RGBA_ListView_NameColor[3], 0))
											{
												float[] newColors = imgui_ColorPicker_GetRGBA_Float("##BuffListView_NameColorPicker");
												state.RGBA_ListView_NameColor[0] = newColors[0];
												state.RGBA_ListView_NameColor[1] = newColors[1];
												state.RGBA_ListView_NameColor[2] = newColors[2];
												state.RGBA_ListView_NameColor[3] = newColors[3];
												state.IsDirty = true;

											}

											imgui_Separator();
											imgui_Text("Progress color picker");
											imgui_SetNextItemWidth(150.0f);
											if (imgui_ColorPicker4_Float("##BuffListView_ProgressColorPicker", state.RGBA_ListView_ProgressBarColor[0], state.RGBA_ListView_ProgressBarColor[1], state.RGBA_ListView_ProgressBarColor[2], state.RGBA_ListView_ProgressBarColor[3], 0))
											{
												float[] newColors = imgui_ColorPicker_GetRGBA_Float("##BuffListView_ProgressColorPicker");
												state.RGBA_ListView_ProgressBarColor[0] = newColors[0];
												state.RGBA_ListView_ProgressBarColor[1] = newColors[1];
												state.RGBA_ListView_ProgressBarColor[2] = newColors[2];
												state.RGBA_ListView_ProgressBarColor[3] = newColors[3];
												state.IsDirty = true;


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

		public class TableRow_XTargetInfo
		{


			public XTargetTypes StateType = XTargetTypes.XTARGET_AUTO_HATER;

			public Int32 NPCID = 0;
			public Int32 SlotID = 0;
			public Int32 PctHPs = 0;
			public Int32 PctAggro = 0;
			public String CleanName;
			public String ShortClassName;
			public Int32 Level;
			public Int32 Distance;
			public (float r, float g, float b, float a) DistanceColor;
			public (float r, float g, float b, float a) NPCConColor;
			public (float r, float g, float b, float a) AggroColor;


			public TableRow_XTargetInfo(Int32 npcid, int slotID)
			{
				NPCID = npcid;
				SlotID = slotID;
			}
			public void Reset()
			{
				NPCID = 0;
				PctHPs = 0;
				PctAggro = 0;
				Level = 0;
				ShortClassName = String.Empty;
				CleanName = string.Empty;
				Distance = 0;
				DistanceColor.r = 0;
				DistanceColor.g = 0;
				DistanceColor.b = 0;
				DistanceColor.a = 0;
			}
		}
		public class TableRow_BuffInfo
		{
			public enum BuffStateType
			{
				Buff,
				Pet,
				Song
			}

			public BuffStateType StateType = BuffStateType.Buff;
			public Int32 BuffType = 0;
			public Int32 CounterTypeID = 0;
			public Int32 CounterNumberValue = 0;
			public Spell Spell;
			public string CasterName = String.Empty;
			public Int32 SpellID = 0;
			public string Name = String.Empty;
			public string DisplayName { get; set; }
			public (float r, float g, float b, float a) DisplayNameColor;
			public Int32 iconID;
			public string HoverOver_Display_Duration { get; set; }
			public string Display_Duration { get; set; }
			public Int32 Duration { get; set; }
			public Int32 MaxDuration_Value { get; set; }
			public string Display_MaxDuration { get; set; }
			public string SimpleDuration { get; set; }
			public (float r, float g, float b, float a) DurationColor;

			public string HitCount = String.Empty;
			public (float r, float g, float b) HitCountColor;

			public int SpellType = 0;

			public string CounterType = "";
			public string Display_CounterNumber = String.Empty;

			public TableRow_BuffInfo(Int32 spellid)
			{
				SpellID = spellid;
			}
		}
		public static Dictionary<string, TableRow_GroupInfo> _groupInfoCache = new Dictionary<string, TableRow_GroupInfo>();
		public static Dictionary<Int32, TableRow_BuffInfo> _personalBuffInfoCache = new Dictionary<int, TableRow_BuffInfo>();
		public static Dictionary<Int32, TableRow_BuffInfo> _petBuffInfoCache = new Dictionary<int, TableRow_BuffInfo>();

		public static Dictionary<Int32, TableRow_BuffInfo> _targetBuffInfoCache = new Dictionary<int, TableRow_BuffInfo>();

		public class TableRow_GroupInfo
		{

			public bool InZone = false;
			public string Name;
			public string DisplayName { get; set; }
			public (float r, float g, float b, float a) DisplayNameColor;
			public Int32 HPPercent = 0;
			public Int32 PetHPPercent = 0;
			public string HP { get; set; }
			public (float r, float g, float b, float a) HPColor;

			public string Mana { get; set; }
			public (float r, float g, float b, float a) ManaColor;

			public string Endurance { get; set; }
			public (float r, float g, float b, float a) EndColor;

			public string Distance { get; set; }

			public (float r, float g, float b, float a) DistanceColor;


			public string AggroPct { get; set; }

			public (float r, float g, float b, float a) AggroColor;

			public string XtargetAggroPct { get; set; }

			public (float r, float g, float b, float a) AggroXTargetColor;
			public string XtargetMinAggroPct { get; set; }

			public (float r, float g, float b, float a) AggroMinXTargetColor;

			public TableRow_GroupInfo()
			{

			}

			public TableRow_GroupInfo(string characterName)
			{
				Name = characterName;
			}
			public class Hotbutton_DynamicButton
			{
				public string Name = String.Empty;
				public string Command = String.Empty;
			}
			public class Hotbutton_DynamicButton_Color
			{
				public string Name = String.Empty;
				public float[] colors = new float[4] { 0.0f, 0.0f, 0.0f, 1.0f };
			}
		}
	}
}
