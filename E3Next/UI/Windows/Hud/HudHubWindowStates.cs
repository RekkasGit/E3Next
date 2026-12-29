using E3Core.Processors;
using E3Core.Utility;
using MonoCore;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using static E3Core.UI.Windows.Hud.HudHubWindow;
using static MonoCore.E3ImGUI;


namespace E3Core.UI.Windows.Hud
{
	public class HudHubWindowStates
	{
		public HudHubWindowStates()
		{
			if (Debugger.IsAttached) return;
			//set all initial windows to not show
			if (Core._MQ2MonoVersion >= 0.422m) ClearWindows();
		}
		private State_PartyWindow _partyWindowState = new State_PartyWindow();
		private State_XTargetWindow _xtargetWindowState = new State_XTargetWindow();

		private State_BuffWindow _buffWindowState = new State_BuffWindow();
		private State_PetBuffWindow _petBuffWindowState = new State_PetBuffWindow();
		private State_DebuffWindow _debuffWindowState = new State_DebuffWindow();
		private State_SongWindow _songWindowState = new State_SongWindow();
		private State_HotbuttonsWindow _hotbuttonWindowState = new State_HotbuttonsWindow();
		private State_PlayerInfoWindow _playerInfoWindowState = new State_PlayerInfoWindow();
		private State_TargetInfoWindow _targetInfoWindowState = new State_TargetInfoWindow();
		private State_SpellInfoWindow _spellInfoWindowState = new State_SpellInfoWindow();
		private State_PeerAAWindow _peerAAWindowState = new State_PeerAAWindow();

		
		public T GetState<T>()
		{
			var type = typeof(T);
			if (type == typeof(State_PartyWindow))
			{
				return (T)(object)_partyWindowState;
			}
			if (type == typeof(State_XTargetWindow))
			{
				return (T)(object)_xtargetWindowState;
			}
			if (type == typeof(State_BuffWindow))
			{
				return (T)(object)_buffWindowState;
			}
			if(type==typeof(State_PetBuffWindow))
			{
				return (T)(object)(_petBuffWindowState);
			}
			if (type == typeof(State_SongWindow))
			{
				return (T)(object)_songWindowState;
			}
			if (type == typeof(State_DebuffWindow))
			{
				return (T)(object)_debuffWindowState;
			}
			if (type == typeof(State_HotbuttonsWindow))
			{
				return (T)(object)_hotbuttonWindowState;
			}
			if (type == typeof(State_PlayerInfoWindow))
			{
				return (T)(object)_playerInfoWindowState;
			}
			if (type == typeof(State_TargetInfoWindow))
			{
				return (T)(object)_targetInfoWindowState;
			}
			if (type == typeof(State_SpellInfoWindow))
			{
				return (T)(object)_spellInfoWindowState;
			}
			if (type == typeof(State_PeerAAWindow))
			{
				return (T)(object)_peerAAWindowState;
			}
			return default(T);
		}
		public void ClearWindows()
		{



			
		}

	}
	public class State_BaseWindow
	{
		public string WindowName;
		public bool IsInitlized = false;
		public Boolean Show = false;
		public bool IsDirty = false;
		/// <summary>Whether the window follows the shared idle fading (HudIdleFade).</summary>
		public virtual bool UseIdleFade { get => false; set { } }
		/// <summary>Stands for what the window shows: when it changes, a faded window comes back.</summary>
		public virtual int GetIdleChangeKey() { return 0; }
	}
	public class State_PartyWindow : State_BaseWindow
	{
		public HashSet<String> GroupMembersAdded = new HashSet<string>();
		
		private float _windowAlpha = 0.8f;
		public float WindowAlpha { get => E3.CharacterSettings.E3Hud_Hub_Alpha; set { E3.CharacterSettings.E3Hud_Hub_Alpha = value; IsDirty = true; } }
 		public bool ShowColumnHP { get => E3.CharacterSettings.E3Hud_Hub_ShowColumnHP; set { E3.CharacterSettings.E3Hud_Hub_ShowColumnHP = value; IsDirty = true; } }
		public bool ShowColumnEnd { get => E3.CharacterSettings.E3Hud_Hub_ShowColumnEnd; set { E3.CharacterSettings.E3Hud_Hub_ShowColumnEnd = value; IsDirty = true; } }
		public bool ShowColumnMana { get => E3.CharacterSettings.E3Hud_Hub_ShowColumnMana; set { E3.CharacterSettings.E3Hud_Hub_ShowColumnMana = value; IsDirty = true; } }
		public bool ShowColumnDistance { get => E3.CharacterSettings.E3Hud_Hub_ShowColumnDistance; set { E3.CharacterSettings.E3Hud_Hub_ShowColumnDistance = value; IsDirty = true; } }
		public string SelectedFont { get => E3.CharacterSettings.E3Hud_Hub_SelectedFont; set { E3.CharacterSettings.E3Hud_Hub_SelectedFont = value; IsDirty = true; } }
		public Int32 SelectedFontSize { get => E3.CharacterSettings.E3Hud_Hub_SelectedFontSize; set { E3.CharacterSettings.E3Hud_Hub_SelectedFontSize = value; IsDirty = true; } }
		public bool ShowGroupOnly { get => E3.CharacterSettings.E3Hud_Hub_ShowGroupOnly; set { E3.CharacterSettings.E3Hud_Hub_ShowGroupOnly = value; IsDirty = true; } }
		public bool ShowColumnAggro { get => E3.CharacterSettings.E3Hud_Hub_ShowColumnAggro; set { E3.CharacterSettings.E3Hud_Hub_ShowColumnAggro = value; IsDirty = true; } }
		public bool ShowColumnAggroXTarget { get => E3.CharacterSettings.E3Hud_Hub_ShowColumnAggroXTarget; set { E3.CharacterSettings.E3Hud_Hub_ShowColumnAggroXTarget = value;IsDirty = true; } }
		public bool ShowColumnAggroMinXTarget { get => E3.CharacterSettings.E3Hud_Hub_ShowColumnAggroMinXTarget; set { E3.CharacterSettings.E3Hud_Hub_ShowColumnAggroMinXTarget = value; IsDirty = true; } }
		public bool Locked { get => E3.CharacterSettings.E3Hud_Hub_Locked; set { E3.CharacterSettings.E3Hud_Hub_Locked = value; IsDirty = true; } }
		public override bool UseIdleFade { get => E3.CharacterSettings.E3Hud_Hub_IdleFade; set { E3.CharacterSettings.E3Hud_Hub_IdleFade = value; IsDirty = true; } }
		public override int GetIdleChangeKey()
		{
			int key = GroupInfo.Count;
			foreach (var row in GroupInfo)
			{
				key = HudIdleFade.CombineKey(key, row.Name == null ? 0 : row.Name.GetHashCode());
				key = HudIdleFade.CombineKey(key, row.HPPercent);
			}
			return key;
		}
		public bool DisplayHPBar { get => E3.CharacterSettings.E3Hud_Hub_DisplayHPBar; set { E3.CharacterSettings.E3Hud_Hub_DisplayHPBar = value; IsDirty = true; } }
		public string LeftClickAction { get => E3.CharacterSettings.E3Hud_Hub_LeftClickAction; set { E3.CharacterSettings.E3Hud_Hub_LeftClickAction = value; IsDirty = true; } }
		public bool ShowTickTimer { get => E3.CharacterSettings.E3Hud_Hub_ShowTickTimer; set { E3.CharacterSettings.E3Hud_Hub_ShowTickTimer = value; IsDirty = true; } }
		public float[] NameColor { get => E3.CharacterSettings.E3Hud_Hub_RGBA_NameColor;  }
		public float[] HealthBarColor { get => E3.CharacterSettings.E3Hud_Hub_RGBA_HealthBar; }
		public float[] PetHealthBarColor { get => E3.CharacterSettings.E3Hud_Hub_RGBA_PetHealthBar; }

		public string PeerSortOrder { get => E3.CharacterSettings.E3Hud_Hub_PeerSortOrder; set { E3.CharacterSettings.E3Hud_Hub_PeerSortOrder = value; IsDirty = true; } }
		public string[] PeerSortOrders = { "Alphabetical", "Me On Top", "By Class" };
		public string[] LeftClickActions = { "Target", "Foreground", "ViewBuffs", "NavToToon" };
		public Int64 LastUpdated = 0;
		public Int64 LastUpdateInterval = 500;

		public List<TableRow_GroupInfo> GroupInfo = new List<TableRow_GroupInfo>();

		public List<string> ColumNameBuffer = new List<string>();
		private float[] nameColors = { 0.95f, 0.85f, 0.35f, 1.0f };
		public string SelectedToonForBuffs = String.Empty;

		public int SelectedRow = -1;
		public string SelectedToonName = String.Empty;
		

		public State_PartyWindow()
		{
			if(Core.CurrentClient== Core.ClientBuild.HailStone) WindowName = $"E3 Party Hud";
			else WindowName = $"E3 Party Hud - {E3.CurrentName}-{E3.CurrentClass.ToString()}-{E3.ServerName}";
			IsDirty = false;
			Show = false;
		}


		public void UpdateSettings_WithoutSaving()
		{
			IsDirty = false;
		}
	}
	public class BuffCacheEntry
	{
		public BuffCacheEntry() { }

		public string Name = String.Empty;
		public Int32 MaxDuration = 0;
		public Int32 SpellIcon = 0;


	}
	public class State_XTargetWindow : State_BaseWindow
	{

		public string XTargetDoubleClickOverrideCommand { get => E3.CharacterSettings.E3Hud_Hub_XTarget_DoubleClickOverrideCommand; }

		public string XTargetDoubleClickOverrideFlags { get => E3.CharacterSettings.E3Hud_Hub_XTarget_DoubleClickOverrideFlags; }
		public float WindowAlpha { get => E3.CharacterSettings.E3Hud_Hub_XTarget_Alpha; set { E3.CharacterSettings.E3Hud_Hub_XTarget_Alpha = value; IsDirty = true; } }
		public string SelectedFont { get => E3.CharacterSettings.E3Hud_Hub_XTarget_SelectedFont; set { E3.CharacterSettings.E3Hud_Hub_XTarget_SelectedFont = value; IsDirty = true; } }
		public Int32 SelectedFontSize { get => E3.CharacterSettings.E3Hud_Hub_XTarget_SelectedFontSize; set { E3.CharacterSettings.E3Hud_Hub_XTarget_SelectedFontSize = value; IsDirty = true; } }

		public bool Locked { get => E3.CharacterSettings.E3Hud_Hub_XTarget_Locked; set { E3.CharacterSettings.E3Hud_Hub_XTarget_Locked = value; IsDirty = true; } }
		public override bool UseIdleFade { get => E3.CharacterSettings.E3Hud_Hub_XTarget_IdleFade; set { E3.CharacterSettings.E3Hud_Hub_XTarget_IdleFade = value; IsDirty = true; } }
		public override int GetIdleChangeKey()
		{
			//whatever slot each mob is in
			int key = 0;
			foreach (var row in XTargetInfo)
			{
				unchecked { key += row.NPCID * 486187739; }
			}
			return key;
		}
	
		public float[] XTargetListView_ProgressBGColor;
		public float[] RGBA_ListView_ProgressBarBlinkColor { get => E3.CharacterSettings.E3Hud_Hub_XTarget_RGBA_ListView_ProgressBarBlinkColor; }
		public float[] RGBA_ListView_ProgressBarColor { get => E3.CharacterSettings.E3Hud_Hub_XTarget_RGBA_ListView_ProgressBarColor; }
		public float[] RGBA_ListView_NameColor { get => E3.CharacterSettings.E3Hud_Hub_XTarget_RGBA_ListView_NameColor; }
		public HashSet<Int32> PreviousBuffs = new HashSet<Int32>();
		public Dictionary<Int32, Int64> NewBuffsTimeStamps = new Dictionary<Int32, Int64>();
		public string PreviousBuffInfo = string.Empty;

		
		public Int64 LastUpdated = 0;
		public Int64 LastUpdateInterval = 250;
		public List<TableRow_XTargetInfo> XTargetInfo = new List<TableRow_XTargetInfo>();


		private int fadeTimeInMS = 1000;
		public double FadeRatio = 0;

		public State_XTargetWindow()
		{
			if (Core.CurrentClient == Core.ClientBuild.HailStone) WindowName = $"E3 XTarget Hud";
			else WindowName =$"E3 XTarget Hud - {E3.CurrentName}-{E3.CurrentClass.ToString()}-{E3.ServerName}";
			Show = false;
			if (!Debugger.IsAttached)
			{
				XTargetListView_ProgressBGColor = GetRGBAFloatsFromColor(imgui_GetColorU32((int)ImGuiCol.WindowBg, 1));
			}
			else
			{
				XTargetListView_ProgressBGColor = new float[4] { 0, 0, 0, 0 };
			}
			FadeRatio = ((double)255) / E3.CharacterSettings.E3Hud_Hub_Buff_FadeTimeInMS;
			IsDirty = false;
			//prepopulate the xtarget information as it frankly never changes.

			for(Int32 i  = 0; i < e3util.XtargetMax; i++)
			{
				XTargetInfo.Add(new TableRow_XTargetInfo(-1,i+1));
			}
		}

		public void UpdateSettings_WithoutSaving()
		{
			IsDirty = false;
		}
	}
	public class State_BuffWindow : State_BaseWindow
	{

	

		public ConcurrentDictionary<Int32, BuffCacheEntry> BuffCache = new ConcurrentDictionary<int, BuffCacheEntry>();
		public float WindowAlpha { get => E3.CharacterSettings.E3Hud_Hub_Buff_Alpha; set { E3.CharacterSettings.E3Hud_Hub_Buff_Alpha = value; IsDirty = true; } }
		public string SelectedFont { get => E3.CharacterSettings.E3Hud_Hub_Buff_SelectedFont; set { E3.CharacterSettings.E3Hud_Hub_Buff_SelectedFont = value; IsDirty = true; } }
		public Int32 SelectedFontSize { get => E3.CharacterSettings.E3Hud_Hub_Buff_SelectedFontSize; set { E3.CharacterSettings.E3Hud_Hub_Buff_SelectedFontSize = value; IsDirty = true; } }

		public int IconSize { get => E3.CharacterSettings.E3Hud_Hub_Buff_IconSize; set { E3.CharacterSettings.E3Hud_Hub_Buff_IconSize = value; IsDirty = true; } }
		public bool Locked { get => E3.CharacterSettings.E3Hud_Hub_Buff_Locked; set { E3.CharacterSettings.E3Hud_Hub_Buff_Locked = value; IsDirty = true; } }
		public override bool UseIdleFade { get => E3.CharacterSettings.E3Hud_Hub_Buff_IdleFade; set { E3.CharacterSettings.E3Hud_Hub_Buff_IdleFade = value; IsDirty = true; } }
		public override int GetIdleChangeKey()
		{
			//the debuffs are shown in this window too
			return HudIdleFade.SpellSetKey(HudIdleFade.SpellSetKey(0, BuffInfo), _state.GetState<State_DebuffWindow>().DebuffInfo);
		}
		public bool ListView { get => E3.CharacterSettings.E3Hud_Hub_Buff_ListView; set { E3.CharacterSettings.E3Hud_Hub_Buff_ListView = value; IsDirty = true; } }
		public bool ShowProgressBars { get => E3.CharacterSettings.E3Hud_Hub_Buff_ShowProgressBars; set { E3.CharacterSettings.E3Hud_Hub_Buff_ShowProgressBars = value; IsDirty = true; } }

		public int FadeTimeInMS
		{
			get { return E3.CharacterSettings.E3Hud_Hub_Buff_FadeTimeInMS; }
			set
			{
				E3.CharacterSettings.E3Hud_Hub_Buff_FadeTimeInMS = value;
				if (fadeTimeInMS < 1) fadeTimeInMS = 1;
				FadeRatio = ((double)255) / value;
				IsDirty = true;
			}
		}
		public float[] BuffListView_ProgressBGColor;
		public float[] RGBA_ListView_ProgressBarBlinkColor { get => E3.CharacterSettings.E3Hud_Hub_Buff_RGBA_ListView_ProgressBarBlinkColor; }
		public float[] RGBA_ListView_ProgressBarColor { get => E3.CharacterSettings.E3Hud_Hub_Buff_RGBA_ListView_ProgressBarColor; }
		public float[] RGBA_ListView_NameColor { get => E3.CharacterSettings.E3Hud_Hub_Buff_RGBA_ListView_NameColor; }

		public HashSet<Int32> PreviousBuffs = new HashSet<Int32>();
		public Dictionary<Int32, Int64> NewBuffsTimeStamps = new Dictionary<Int32, Int64>();
		public string PreviousBuffInfo = string.Empty;
		
		public Int64 LastUpdated = 0;
		public Int64 LastUpdateInterval = 500;
		public List<TableRow_BuffInfo> BuffInfo = new List<TableRow_BuffInfo>();

	
		private int fadeTimeInMS = 1000;
		public double FadeRatio = 0;
	
		public State_BuffWindow()
		{
			if (Core.CurrentClient == Core.ClientBuild.HailStone) WindowName = $"E3 Buff Hud";
			else WindowName = $"E3 Buff Hud - {E3.CurrentName}-{E3.CurrentClass.ToString()}-{E3.ServerName}";
			if (!Debugger.IsAttached)
			{
				BuffListView_ProgressBGColor = GetRGBAFloatsFromColor(imgui_GetColorU32((int)ImGuiCol.WindowBg, 1));
			}
			else
			{
				BuffListView_ProgressBGColor = new float[4] { 0, 0, 0, 0 };
			}
			FadeRatio = ((double)255) / E3.CharacterSettings.E3Hud_Hub_Buff_FadeTimeInMS;
			IsDirty = false;
		}

		public void UpdateSettings_WithoutSaving()
		{
			IsDirty = false;
		}
	}

	

	public class State_PetBuffWindow:State_BaseWindow
	{

		public ConcurrentDictionary<Int32, BuffCacheEntry> BuffCache = new ConcurrentDictionary<int, BuffCacheEntry>();
		public float WindowAlpha { get => E3.CharacterSettings.E3Hud_Hub_PetBuff_Alpha; set { E3.CharacterSettings.E3Hud_Hub_PetBuff_Alpha = value; IsDirty = true; } }
		public string SelectedFont { get => E3.CharacterSettings.E3Hud_Hub_PetBuff_SelectedFont; set { E3.CharacterSettings.E3Hud_Hub_PetBuff_SelectedFont = value; IsDirty = true; } }
		public Int32 SelectedFontSize { get => E3.CharacterSettings.E3Hud_Hub_PetBuff_SelectedFontSize; set { E3.CharacterSettings.E3Hud_Hub_PetBuff_SelectedFontSize = value; IsDirty = true; } }

		public int IconSize { get => E3.CharacterSettings.E3Hud_Hub_PetBuff_IconSize; set { E3.CharacterSettings.E3Hud_Hub_PetBuff_IconSize = value; IsDirty = true; } }
		public bool Locked { get => E3.CharacterSettings.E3Hud_Hub_PetBuff_Locked; set { E3.CharacterSettings.E3Hud_Hub_PetBuff_Locked = value; IsDirty = true; } }
		public override bool UseIdleFade { get => E3.CharacterSettings.E3Hud_Hub_PetBuff_IdleFade; set { E3.CharacterSettings.E3Hud_Hub_PetBuff_IdleFade = value; IsDirty = true; } }
		public override int GetIdleChangeKey()
		{
			return HudIdleFade.SpellSetKey(HudIdleFade.SpellSetKey(0, BuffInfo), DeBuffInfo);
		}
		public bool ListView { get => E3.CharacterSettings.E3Hud_Hub_PetBuff_ListView; set { E3.CharacterSettings.E3Hud_Hub_PetBuff_ListView = value; IsDirty = true; } }
		public bool ShowProgressBars { get => E3.CharacterSettings.E3Hud_Hub_PetBuff_ShowProgressBars; set { E3.CharacterSettings.E3Hud_Hub_PetBuff_ShowProgressBars = value; IsDirty = true; } }

		public int FadeTimeInMS
		{
			get { return E3.CharacterSettings.E3Hud_Hub_PetBuff_FadeTimeInMS; }
			set
			{
				E3.CharacterSettings.E3Hud_Hub_PetBuff_FadeTimeInMS = value;
				if (fadeTimeInMS < 1) fadeTimeInMS = 1;
				FadeRatio = ((double)255) / value;
				IsDirty = true;
			}
		}
	
		public HashSet<Int32> PreviousBuffs = new HashSet<Int32>();
		public Dictionary<Int32, Int64> NewBuffsTimeStamps = new Dictionary<Int32, Int64>();
		public string PreviousBuffInfo = string.Empty;

		public Int64 LastUpdated = 0;
		public Int64 LastUpdateInterval = 500;
		public List<TableRow_BuffInfo> BuffInfo = new List<TableRow_BuffInfo>();
		public List<TableRow_BuffInfo> DeBuffInfo = new List<TableRow_BuffInfo>();

		private Int32 iconSize = 40;
		//public Int32 FontSize = 8;
		private int fadeTimeInMS = 1000;
		public double FadeRatio = 0;

		public State_PetBuffWindow()
		{
			if (Core.CurrentClient == Core.ClientBuild.HailStone) WindowName = $"E3 Pet Buff";
			else WindowName =$"E3 Pet Buff Hud - {E3.CurrentName}-{E3.CurrentClass.ToString()}-{E3.ServerName}";
			FadeRatio = ((double)255) / E3.CharacterSettings.E3Hud_Hub_PetBuff_FadeTimeInMS;
			IsDirty = false;
		}

		public void UpdateSettings_WithoutSaving()
		{
			IsDirty = false;
		}
	}
	public class State_SongWindow : State_BaseWindow
	{
		private float _windowAlpha = 0.8f;

		public float WindowAlpha { get => E3.CharacterSettings.E3Hud_Hub_Song_Alpha; set { E3.CharacterSettings.E3Hud_Hub_Song_Alpha = value; IsDirty = true; } }
		public string SelectedFont { get => E3.CharacterSettings.E3Hud_Hub_Song_SelectedFont; set { E3.CharacterSettings.E3Hud_Hub_Song_SelectedFont = value; IsDirty = true; } }
		public Int32 SelectedFontSize { get => E3.CharacterSettings.E3Hud_Hub_Song_SelectedFontSize; set { E3.CharacterSettings.E3Hud_Hub_Song_SelectedFontSize = value; IsDirty = true; } }

		public int IconSize { get => E3.CharacterSettings.E3Hud_Hub_Song_IconSize; set { E3.CharacterSettings.E3Hud_Hub_Song_IconSize = value; IsDirty = true; } }
		public bool Locked { get => E3.CharacterSettings.E3Hud_Hub_Song_Locked; set { E3.CharacterSettings.E3Hud_Hub_Song_Locked = value; IsDirty = true; } }
		public override bool UseIdleFade { get => E3.CharacterSettings.E3Hud_Hub_Song_IdleFade; set { E3.CharacterSettings.E3Hud_Hub_Song_IdleFade = value; IsDirty = true; } }
		public override int GetIdleChangeKey()
		{
			return HudIdleFade.SpellSetKey(0, SongInfo);
		}
		public bool ListView { get => E3.CharacterSettings.E3Hud_Hub_Song_ListView; set { E3.CharacterSettings.E3Hud_Hub_Song_ListView = value; IsDirty = true; } }
		public bool ShowProgressBars { get => E3.CharacterSettings.E3Hud_Hub_Song_ShowProgressBars; set { E3.CharacterSettings.E3Hud_Hub_Song_ShowProgressBars = value; IsDirty = true; } }

		public int FadeTimeInMS
		{
			get { return E3.CharacterSettings.E3Hud_Hub_Song_FadeTimeInMS; }
			set
			{
				E3.CharacterSettings.E3Hud_Hub_Song_FadeTimeInMS = value;
				if (fadeTimeInMS < 1) fadeTimeInMS = 1;
				FadeRatio = ((double)255) / value;
				IsDirty = true;
			}
		}
		public List<TableRow_BuffInfo> SongInfo = new List<TableRow_BuffInfo>();
		public Int32 FontSize = 8;
		private int fadeTimeInMS = 1000;
		public double FadeRatio = 0;
		
		public State_SongWindow()
		{
			if (Core.CurrentClient == Core.ClientBuild.HailStone) WindowName = $"E3 Song Hud";
			else WindowName = $"E3 Song Hud - {E3.CurrentName}-{E3.CurrentClass.ToString()}-{E3.ServerName}";
			FadeRatio = ((double)255) / E3.CharacterSettings.E3Hud_Hub_Song_FadeTimeInMS;
			IsDirty = false;
		}
		public void UpdateSettings_WithoutSaving()
		{
			IsDirty = false;
		}
	}



	public class State_HotbuttonsWindow:State_BaseWindow
	{	
		
		public float WindowAlpha { get => E3.CharacterSettings.E3Hud_Hub_HotButtons_Alpha; set { E3.CharacterSettings.E3Hud_Hub_HotButtons_Alpha = value; IsDirty = true; } }
		public string SelectedFont { get => E3.CharacterSettings.E3Hud_Hub_HotButtons_SelectedFont; set { E3.CharacterSettings.E3Hud_Hub_HotButtons_SelectedFont = value; IsDirty = true; } }
		public Int32 SelectedFontSize { get => E3.CharacterSettings.E3Hud_Hub_HotButtons_SelectedFontSize; set { E3.CharacterSettings.E3Hud_Hub_HotButtons_SelectedFontSize = value; IsDirty = true; } }

		public int ButtonSizeX { get => E3.CharacterSettings.E3Hud_Hub_HotButtons_ButtonSizeX; set {E3.CharacterSettings.E3Hud_Hub_HotButtons_ButtonSizeX = value; IsDirty=true; } }
		public int ButtonSizeY { get => E3.CharacterSettings.E3Hud_Hub_HotButtons_ButtonSizeY; set { E3.CharacterSettings.E3Hud_Hub_HotButtons_ButtonSizeY = value; IsDirty = true; } }
		public bool Locked { get => E3.CharacterSettings.E3Hud_Hub_HotButtons_Locked; set { E3.CharacterSettings.E3Hud_Hub_HotButtons_Locked = value; IsDirty = true; } }
		public override bool UseIdleFade { get => E3.CharacterSettings.E3Hud_Hub_HotButtons_IdleFade; set { E3.CharacterSettings.E3Hud_Hub_HotButtons_IdleFade = value; IsDirty = true; } }



		public State_HotbuttonsWindow()
		{
			if (Core.CurrentClient == Core.ClientBuild.HailStone) WindowName = $"E3 Hotbutton Hud";
			else WindowName = $"E3 Hotbutton Hud - {E3.CurrentName}-{E3.CurrentClass.ToString()}-{E3.ServerName}";
			IsDirty = false;
		}

		public void UpdateSettings_WithoutSaving()
		{
			IsDirty = false;
		}
	}

	public class State_DebuffWindow:State_BaseWindow
	{

		public float WindowAlpha { get => E3.CharacterSettings.E3Hud_Hub_Debuff_Alpha; set { E3.CharacterSettings.E3Hud_Hub_Debuff_Alpha = value; IsDirty = true; } }
		public bool Detached { get => E3.CharacterSettings.E3Hud_Hub_Debuff_Detached; set { E3.CharacterSettings.E3Hud_Hub_Debuff_Detached = value; IsDirty = true; } }
		public string SelectedFont { get => E3.CharacterSettings.E3Hud_Hub_Debuff_SelectedFont; set { E3.CharacterSettings.E3Hud_Hub_Debuff_SelectedFont = value; IsDirty = true; } }
		public Int32 SelectedFontSize { get => E3.CharacterSettings.E3Hud_Hub_Debuff_SelectedFontSize; set { E3.CharacterSettings.E3Hud_Hub_Debuff_SelectedFontSize = value; IsDirty = true; } }

		public int IconSize { get => E3.CharacterSettings.E3Hud_Hub_Debuff_IconSize; set { E3.CharacterSettings.E3Hud_Hub_Debuff_IconSize = value; IsDirty = true; } }
		public bool Locked { get => E3.CharacterSettings.E3Hud_Hub_Debuff_Locked; set { E3.CharacterSettings.E3Hud_Hub_Debuff_Locked = value; IsDirty = true; } }
		public bool ListView { get => E3.CharacterSettings.E3Hud_Hub_Debuff_ListView; set { E3.CharacterSettings.E3Hud_Hub_Debuff_ListView = value; IsDirty = true; } }

		public int FadeTimeInMS
		{
			get { return E3.CharacterSettings.E3Hud_Hub_Debuff_FadeTimeInMS; }
			set
			{
				E3.CharacterSettings.E3Hud_Hub_Debuff_FadeTimeInMS = value;
				if (fadeTimeInMS < 1) fadeTimeInMS = 1;
				FadeRatio = ((double)255) / value;
				IsDirty = true;
			}
		}
	
		public List<TableRow_BuffInfo> DebuffInfo = new List<TableRow_BuffInfo>();
		public Int32 FontSize = 8;
		private int fadeTimeInMS = 1000;
		public double FadeRatio = 0;
		public State_DebuffWindow()
		{
			if (Core.CurrentClient == Core.ClientBuild.HailStone) WindowName = $"E3 Debuff Hud";
			else WindowName = $"E3 Debuff Hud - {E3.CurrentName}-{E3.CurrentClass.ToString()}-{E3.ServerName}";
			FadeRatio = ((double)255) / E3.CharacterSettings.E3Hud_Hub_Debuff_FadeTimeInMS;
			IsDirty = false;
		}

		public void UpdateSettings_WithoutSaving()
		{

			IsDirty = false;

		}

	}
	public class State_PlayerInfoWindow:State_BaseWindow
	{
		public bool InCombat = false;
		string _playerInfoDisplay = String.Empty;
		Int32 _playerInfoDispleyLevel = 0;
		public string SelectedFont { get => E3.CharacterSettings.E3Hud_Hub_PlayerInfo_SelectedFont; set { E3.CharacterSettings.E3Hud_Hub_PlayerInfo_SelectedFont = value; IsDirty = true; } }
		public Int32 SelectedFontSize { get => E3.CharacterSettings.E3Hud_Hub_PlayerInfo_SelectedFontSize; set { E3.CharacterSettings.E3Hud_Hub_PlayerInfo_SelectedFontSize = value; IsDirty = true; } }

		public float WindowAlpha { get => E3.CharacterSettings.E3Hud_Hub_PlayerInfo_Alpha; set { E3.CharacterSettings.E3Hud_Hub_PlayerInfo_Alpha = value; IsDirty = true; } }
		public bool Locked { get => E3.CharacterSettings.E3Hud_Hub_PlayerInfo_Locked; set { E3.CharacterSettings.E3Hud_Hub_PlayerInfo_Locked = value; IsDirty = true; } }
		public override bool UseIdleFade { get => E3.CharacterSettings.E3Hud_Hub_PlayerInfo_IdleFade; set { E3.CharacterSettings.E3Hud_Hub_PlayerInfo_IdleFade = value; IsDirty = true; } }
		public override int GetIdleChangeKey()
		{
			int key = HudIdleFade.CombineKey(PlayerHPCurrent, PlayerManaCurrent);
			key = HudIdleFade.CombineKey(key, PlayerEndCurrent);
			return HudIdleFade.CombineKey(key, CastSpellID);
		}
		public string DisplayHPCurrent = String.Empty;
		public string DisplayHPMax = String.Empty;
		public string DisplayManaCurrent = String.Empty;
		public string DisplayManaMax = String.Empty;
		public string DisplayEndCurrent = String.Empty;
		public string DisplayEndMax = String.Empty;
		public string DisplayExp = String.Empty;
		public string DisplayAA = String.Empty;
		public string PreviousDisc = String.Empty;
		public string ActiveDisc = String.Empty;
		public Int64 PreviousDiscTimeStamp = 0;
		public String Display_ActiveDiscTimeleft = String.Empty;
		public Decimal ActiveDiscPercentLeft = 0;
		// The local player's cast, polled faster than the rest of the window so short casts are not missed.
		public Int32 CastSpellID = 0;
		public Int64 CastTotalMs = 0;
		public Int64 CastEndTimeStamp = 0;
		public Int64 CastLastUpdated = 0;
		public const Int64 CastUpdateInterval_Initial = 100;
		public Int64 CastUpdateInterval = CastUpdateInterval_Initial;
		public string DisplayPlayerInfo { get => _playerInfoDisplay; set => _playerInfoDisplay = value; }
		public int DisplayPlayerInfo_Level { get => _playerInfoDispleyLevel; set => _playerInfoDispleyLevel = value; }
		public Int64 PlayerInfoLastUpdated = 0;
		public Int64 PlayerInfoUpdateInterval = 500;
		public int PlayerLevel = 0;
		public int PlayerHPPercent = 0;
		public int PlayerHPCurrent = 0;
		public int PlayerHPMax = 0;
		public int PlayerManaPercent = 0;
		public int PlayerManaCurrent = 0;
		public int PlayerManaMax = 0;
		public int PlayerEndPercent = 0;
		public int PlayerEndCurrent = 0;
		public int PlayerEndMax = 0;
		public List<string> DefaultColumns = new List<string>() { "hp", "resource" };
		public List<string> DefaultColumnsWithDisc = new List<string>() { "hp", "resource", "disc" };
		public Decimal PlayerExp = 0m;
		public int PlayerAAPoints = 0;
		public (float r, float g, float b, float a) PlayerHPColor;
		public (float r, float g, float b, float a) PlayerManaColor;
		public (float r, float g, float b, float a) PlayerEndColor;
		public float[] DiscProgressBarColor { get => E3.CharacterSettings.E3Hud_Hub_PlayerInfo_RGBA_DiscProgressBar; }
		public bool ShowHPAsPercent { get => E3.CharacterSettings.E3Hud_Hub_PlayerInfo_ShowHPAsPercent; set { E3.CharacterSettings.E3Hud_Hub_PlayerInfo_ShowHPAsPercent = value; IsDirty = true; } }
		public bool ShowManaAsPercent { get => E3.CharacterSettings.E3Hud_Hub_PlayerInfo_ShowManaAsPercent; set { E3.CharacterSettings.E3Hud_Hub_PlayerInfo_ShowManaAsPercent = value; IsDirty = true; } }
		public bool ShowEndAsPercent { get => E3.CharacterSettings.E3Hud_Hub_PlayerInfo_ShowEndAsPercent; set { E3.CharacterSettings.E3Hud_Hub_PlayerInfo_ShowEndAsPercent = value; IsDirty = true; } }
		public bool ShowProgressBars { get => E3.CharacterSettings.E3Hud_Hub_PlayerInfo_ShowProgressBars; set { E3.CharacterSettings.E3Hud_Hub_PlayerInfo_ShowProgressBars = value; IsDirty = true; } }
		public bool ShowCastBar { get => E3.CharacterSettings.E3Hud_Hub_PlayerInfo_ShowCastBar; set { E3.CharacterSettings.E3Hud_Hub_PlayerInfo_ShowCastBar = value; IsDirty = true; } }
		public float[] CastBarColor { get => E3.CharacterSettings.E3Hud_Hub_PlayerInfo_RGBA_CastBar; }

		public string Display = "";
		public State_PlayerInfoWindow()
		{
			if (Core.CurrentClient == Core.ClientBuild.HailStone) WindowName = $"E3 PlayerInfo Hud";
			else WindowName = $"E3 PlayerInfo Hud - {E3.CurrentName}-{E3.CurrentClass.ToString()}-{E3.ServerName}";
			IsDirty = false;
		}
		public void UpdateSettings_WithoutSaving()
		{
			IsDirty = false;
		}
	}
	public class State_PeerAAWindow:State_BaseWindow
	{
		
		public float WindowAlpha = 0.8f;
		public List<(string Name, string AAPoints)> PeerAAInfo = new List<(string Name, string AAPoints)>();
		public Int64 LastUpdated = 0;
		public Int64 UpdateInterval = 1000;
		public State_PeerAAWindow()
		{
			if (Core.CurrentClient == Core.ClientBuild.HailStone) WindowName = $"E3 Peer AA";
			else WindowName = $"E3 Peer AA - {E3.CurrentName}-{E3.CurrentClass.ToString()}-{E3.ServerName}";
			IsDirty = false;
			Show = false;
		}
	}
	public class State_SpellInfoWindow:State_BaseWindow
	{
		public Data.Spell SpellInfo_Data = null;
		public Boolean SpellInfo_Show = false;
	
		public State_SpellInfoWindow()
		{
			if (Core.CurrentClient == Core.ClientBuild.HailStone) WindowName = $"E3 Spell Info";
			else WindowName = "E3 Spell Info";
			IsDirty = false;
		}

	}
	public class State_TargetInfoWindow:State_BaseWindow
	{
	
		public int IconSize { get => E3.CharacterSettings.E3Hud_Hub_TargetInfo_IconSize; set { E3.CharacterSettings.E3Hud_Hub_TargetInfo_IconSize = value; IsDirty = true; } }

		public string SelectedFont { get => E3.CharacterSettings.E3Hud_Hub_TargetInfo_SelectedFont; set { E3.CharacterSettings.E3Hud_Hub_TargetInfo_SelectedFont = value; IsDirty = true; } }
		public Int32 SelectedFontSize { get => E3.CharacterSettings.E3Hud_Hub_TargetInfo_SelectedFontSize; set { E3.CharacterSettings.E3Hud_Hub_TargetInfo_SelectedFontSize = value; IsDirty = true; } }
		
		public float WindowAlpha { get => E3.CharacterSettings.E3Hud_Hub_TargetInfo_Alpha; set { E3.CharacterSettings.E3Hud_Hub_TargetInfo_Alpha = value; IsDirty = true; } }
		public bool Locked { get => E3.CharacterSettings.E3Hud_Hub_TargetInfo_Locked; set { E3.CharacterSettings.E3Hud_Hub_TargetInfo_Locked = value; IsDirty = true; } }
		public override bool UseIdleFade { get => E3.CharacterSettings.E3Hud_Hub_TargetInfo_IdleFade; set { E3.CharacterSettings.E3Hud_Hub_TargetInfo_IdleFade = value; IsDirty = true; } }
		public override int GetIdleChangeKey()
		{
			return HasTarget ? HudIdleFade.CombineKey(TargetID, TargetHP) : 0;
		}
		// 0=off (con-colored text), 1=border around name, 2=border around name+HP
		public int ConColorBorder { get => E3.CharacterSettings.E3Hud_Hub_TargetInfo_ConColorBorder; set { E3.CharacterSettings.E3Hud_Hub_TargetInfo_ConColorBorder = value; IsDirty = true; } }
	
		public Int64 TargetInfoLastUpdated = 0;
		public Int64 TargetInfoUpdateInterval = 100;
		public bool HasTarget = false;
		public string TargetName = string.Empty;
		public string TargetRawName = String.Empty;
		public Int32 TargetID = 0;
		public string TypeDesc = string.Empty;
		public string Display_TargetName = String.Empty;
		public string PreviousTargetName = String.Empty;
		public float TargetNameSize = 0;
		public int TargetHP = 0;
		public int TargetLevel = 0;
		public string TargetClassName = string.Empty;
		public double TargetDistance = 0;
		public string TargetDistanceString;
		public string Display_LevelAndClassString = String.Empty;
		public (float r, float g, float b, float a) TargetNameColor;
		public (float r, float g, float b, float a) TargetDistanceColor;
		public List<TableRow_BuffInfo> TargetBuffs = new List<TableRow_BuffInfo>();
		public string TargetBuffCountString = String.Empty;
		public Int64 TargetBuffLastUpdated = 0;
		public Int64 TargetBuffUpdateInterval = 500;
		public int PreviousTargetID = 0;
		public string NoTargetText = "No Target";
		public float NoTargetTextWidth = 0;
		public String Display_MyAggroPercent = String.Empty;
		public Decimal SecondAggroPercent = Decimal.Zero;
		public string SecondAggroName = String.Empty;
		public Decimal MyAggroPercent = Decimal.Zero;
		public string SecondaryAggroOrTopAggroNotUs = String.Empty;
		public string Display_SecondAggroName = String.Empty;
		public float Display_SecondAggroNameSize = 0;
		public float Display_CurrentNameSize = 0;

		public State_TargetInfoWindow()
		{
			if (Core.CurrentClient == Core.ClientBuild.HailStone) WindowName = $"E3 TargetInfo Hud";
			else WindowName = $"E3 TargetInfo Hud - {E3.CurrentName}-{E3.CurrentClass.ToString()}-{E3.ServerName}";
			IsDirty = false;
		}
		public void UpdateSettings_WithoutSaving()
		{
			IsDirty = false;
		}
	}
}
