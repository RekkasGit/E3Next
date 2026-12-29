using E3Core.Processors;
using E3Core.Utility;
using MonoCore;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using static MonoCore.E3ImGUI;

namespace E3Core.UI.Windows.Hud
{
	/// <summary>
	/// Idle fading for the /e3hud_ windows: a window nothing has happened in for a while fades to a low opacity and
	/// comes back when the mouse is over it, when what it shows changes, or while a chosen condition holds.
	/// The settings are shared by every window ([E3Hud_IdleFade], the Theme window of /e3config); a window can only opt
	/// out, in its right-click menu. Each window has its own timer, so one of these belongs to each.
	///
	/// Use it around the window, so that the window is ended before the style is popped:
	///		HudIdleFade.RefreshConditions();   // before any MQ.GetDelayLock()
	///		using (fade.Begin(...))
	///		using (var window = ImGUIWindow.Aquire()) { imgui_SetNextWindowBgAlpha(alpha * fade.Opacity); ... }
	/// </summary>
	public class HudIdleFade : IDisposable
	{
		public const int MaxStayVisibleMS = 30000;
		public const int MaxFadeDurationMS = 3000;
		// How often the combat, target and pet conditions are read, once for all the windows.
		private const int ConditionIntervalMS = 250;
		// How long HSMono may keep the drawing of a window that is fading.
		private const int AnimationFrameMS = 16;
		// The longest step a fade takes at once, so that a slow frame does not make it jump.
		private const int MaxStepMS = 100;
		// Not drawn for this long (closed, or the UI was hidden): start again fully visible. Longer than any keep time.
		private const int RestartAfterMS = 2000;
		// Dear ImGui hides a window whose style alpha is 0, and it could then not be hovered.
		private const float MinStyleAlpha = 0.001f;

		private static readonly Dictionary<string, HudIdleFade> _fades = new Dictionary<string, HudIdleFade>();
		private static Int64 _conditionsNextCheck = 0;
		private static bool _conditionsHold = false;
		private static bool _hoverSupported = true;

		private readonly string _windowName;
		private PushStyle _style = null;
		private bool _enabled = false;
		private float _shown = 1f;          // 0 = idle opacity, 1 = fully visible
		private bool _waking = false;       // fading in; runs to the end even if its cause is gone
		private bool _animating = false;
		private bool _held = false;
		private bool _hovered = false;      // from the last drawing: it is known only once the window has begun
		private bool _popupOpen = false;    // the same, for the window's right-click menu
		private Int64 _idleSince = 0;       // the stay visible time runs from here
		private Int64 _lastDrawn = -1;
		private int? _changeKey = null;

		/// <summary>What to multiply the window's own alpha by: 1 unless it is fading or faded.</summary>
		public float Opacity { get; private set; } = 1f;

		private HudIdleFade(string windowName)
		{
			_windowName = windowName;
		}

		/// <summary>The fade of one window. Called from the UI thread only.</summary>
		public static HudIdleFade For(string windowName)
		{
			if (!_fades.TryGetValue(windowName, out var fade))
			{
				fade = new HudIdleFade(windowName);
				_fades.Add(windowName, fade);
			}
			return fade;
		}

		/// <summary>
		/// Reads the conditions that keep every window visible. It takes the delay lock itself, and releasing that would
		/// release a caller's too: call it before taking one.
		/// </summary>
		public static void RefreshConditions()
		{
			var settings = E3.CharacterSettings;
			if (!settings.E3Hud_IdleFade_Enabled) return;
			if (!e3util.ShouldCheck(ref _conditionsNextCheck, ConditionIntervalMS)) return;

			using (E3.MQ.GetDelayLock())
			{
				_conditionsHold =
					(settings.E3Hud_IdleFade_KeepInCombat && InCombat()) ||
					(settings.E3Hud_IdleFade_KeepWithTarget && E3.MQ.Query<Int32>("${Target.ID}") > 0) ||
					(settings.E3Hud_IdleFade_KeepWithPet && E3.MQ.Query<Int32>("${Me.Pet.ID}") > 0);
			}
		}

		// Auto attack counts too: the combat state only follows once the server says so.
		private static bool InCombat()
		{
			return Basics.InGameCombat() || E3.MQ.Query<bool>("${Me.Combat}");
		}

		/// <summary>
		/// Steps the fade and applies it to what is drawn until Dispose. changeKey stands for what the window shows: a
		/// different one than last time counts as a change.
		/// </summary>
		public HudIdleFade Begin(bool useIdleFade, int changeKey)
		{
			var settings = E3.CharacterSettings;
			Int64 now = Core.StopWatch.ElapsedMilliseconds;

			_enabled = useIdleFade && settings.E3Hud_IdleFade_Enabled;
			if (!_enabled || _lastDrawn < 0 || now - _lastDrawn > RestartAfterMS)
			{
				Restart(now);
			}

			bool changed = _changeKey.HasValue && _changeKey.Value != changeKey;
			_changeKey = changeKey;

			if (_enabled)
			{
				_held = _popupOpen || _conditionsHold || (_hovered && settings.E3Hud_IdleFade_ShowOnHover);
				Step(now, _held || (changed && settings.E3Hud_IdleFade_ShowOnChange),
					Clamp(settings.E3Hud_IdleFade_StayVisibleMS, MaxStayVisibleMS),
					Clamp(settings.E3Hud_IdleFade_FadeDurationMS, MaxFadeDurationMS));
			}
			_lastDrawn = now;
			_hovered = false;
			_popupOpen = false;
			PopupContextOpened = false;

			float idleOpacity = Clamp(settings.E3Hud_IdleFade_IdleOpacity, 100) / 100f;
			Opacity = idleOpacity + (1f - idleOpacity) * _shown;
			if (Opacity < 1f)
			{
				float styleAlpha = imgui_GetStyleVarFloat((int)ImGuiStyleVar.Alpha) * Opacity;
				_style = PushStyle.Aquire();
				_style.PushStyleVarFloat((int)ImGuiStyleVar.Alpha, Math.Max(MinStyleAlpha, styleAlpha));
				DrawOpacity = Opacity;
			}
			return this;
		}

		private void Restart(Int64 now)
		{
			_shown = 1f;
			_waking = false;
			_animating = false;
			_held = false;
			_hovered = false;
			_popupOpen = false;
			_idleSince = now;
			_changeKey = null;
		}

		private void Step(Int64 now, bool active, int stayVisibleMS, int fadeDurationMS)
		{
			// The first frame of a fade only starts it: the time before it was not spent fading.
			float step = 1f;
			if (fadeDurationMS > 0)
			{
				step = _animating ? Math.Min(now - _lastDrawn, MaxStepMS) / (float)fadeDurationMS : 0f;
			}

			if (active) _waking = true;
			if (_waking)
			{
				_shown = Math.Min(1f, _shown + step);
				_animating = _shown < 1f;
				if (!_animating)
				{
					_waking = false;
					_idleSince = now;
				}
			}
			else if (now - _idleSince >= stayVisibleMS)
			{
				_shown = Math.Max(0f, _shown - step);
				_animating = _shown > 0f;
			}
			else
			{
				_animating = false;
			}
		}

		/// <summary>Call it inside the window: notes whether the mouse is over it.</summary>
		public void CheckHover()
		{
			if (!_enabled || !_hoverSupported) return;
			try
			{
				_hovered = QueryHover();
			}
			catch (Exception)
			{
				// An older plugin without the call: the windows still fade, hovering does not bring them back.
				_hoverSupported = false;
			}
		}

		// Its own method: a missing internal call throws when the method calling it runs, which CheckHover catches.
		[MethodImpl(MethodImplOptions.NoInlining)]
		private static bool QueryHover()
		{
			return imgui_IsWindowHovered();
		}

		/// <summary>For a window that finds out itself whether the mouse is over it.</summary>
		public void SetHovered(bool hovered)
		{
			_hovered = hovered;
		}

		public void Dispose()
		{
			DrawOpacity = 1f;
			if (_style != null)
			{
				_style.Dispose();
				_style = null;
			}
			_popupOpen = PopupContextOpened;
			LimitWindowKeep(_windowName, GetKeepLimit());
		}

		// How long HSMono may keep this drawing, on top of the window's own keep time; 0 = no limit.
		private int GetKeepLimit()
		{
			if (!_enabled) return 0;
			bool wake = _popupOpen || (_hovered && E3.CharacterSettings.E3Hud_IdleFade_ShowOnHover);
			if (_animating || (wake && _shown < 1f)) return AnimationFrameMS;
			if (_shown >= 1f && !_held && !wake)
			{
				// Draw again when the fade is due.
				Int64 left = Clamp(E3.CharacterSettings.E3Hud_IdleFade_StayVisibleMS, MaxStayVisibleMS) - (_lastDrawn - _idleSince);
				return (int)Math.Max(AnimationFrameMS, left);
			}
			return 0;
		}

		public static int Clamp(int value, int max)
		{
			return Math.Max(0, Math.Min(max, value));
		}

		/// <summary>
		/// The right-click menu item of every hud window. Returns the new value.
		/// </summary>
		public static bool RenderMenuItem(string windowName, bool useIdleFade)
		{
			string id = $"##idlefade_{windowName}";
			if (imgui_Checkbox(id, useIdleFade)) useIdleFade = imgui_Checkbox_Get(id);
			imgui_SameLine(0);
			imgui_Text(E3.CharacterSettings.E3Hud_IdleFade_Enabled ? "Use global idle fading" : "Use global idle fading (now off)");
			return useIdleFade;
		}

		/// <summary>/e3hud_fade [on|off]; without either it switches.</summary>
		public static void FadeCommand(List<string> args)
		{
			var settings = E3.CharacterSettings;
			bool enabled = !settings.E3Hud_IdleFade_Enabled;
			if (args.Count > 0)
			{
				if (args[0].Equals("on", StringComparison.OrdinalIgnoreCase)) enabled = true;
				else if (args[0].Equals("off", StringComparison.OrdinalIgnoreCase)) enabled = false;
				else
				{
					E3.MQ.Write("Usage: /e3hud_fade [on|off]");
					return;
				}
			}
			if (enabled != settings.E3Hud_IdleFade_Enabled)
			{
				settings.E3Hud_IdleFade_Enabled = enabled;
				settings.SaveData();
			}
			E3.MQ.Write($"Hud idle fading is {(enabled ? "on" : "off")}");
		}

		/// <summary>One more value for a change key.</summary>
		public static int CombineKey(int key, int value)
		{
			unchecked { return key * 31 + value; }
		}

		/// <summary>A change key for a set of spells, whatever their order.</summary>
		public static int SpellSetKey(int key, List<HudHubWindow.TableRow_BuffInfo> rows)
		{
			unchecked
			{
				foreach (var row in rows) key += (row.SpellID + 1) * 486187739;
			}
			return key;
		}
	}
}
