using E3Core.Processors;
using MonoCore;
using System;
using static MonoCore.E3ImGUI;

namespace E3Core.UI.Windows.Hud
{
	public static partial class HudHubWindow
	{
		private static void RenderButtonsWindow()
		{
			var state = _state.GetState<State_HotbuttonsWindow>();
			RenderHudWindow(state, state.WindowAlpha, state.Locked, null, RenderHotbuttons, 430, 20, 300, 150);
		}
		private static void RenderHotbuttons()
		{
			var state = _state.GetState<State_HotbuttonsWindow>();
			var buttons = E3.CharacterSettings.E3Hud_Hub_HotButtons_DynamicButtons;
			if (buttons.Count == 0)
			{
				imgui_TextColored(0.7f, 0.7f, 0.7f, 1.0f, "No hot buttons configured.");
				return;
			}

			// The buttons sit straight in the window, wrapped to its width; there is no table or header strip.
			const float buttonSpacing = 5f;
			float widthAvail = imgui_GetContentRegionAvailX();
			Int32 buttonsPerRow = (int)((widthAvail + buttonSpacing) / (state.ButtonSizeX + buttonSpacing));
			if (buttonsPerRow < 1) buttonsPerRow = 1;

			Int32 counter = 0;
			foreach (var buttonInfo in buttons)
			{
				if (counter % buttonsPerRow != 0)
				{
					imgui_SameLine(0, buttonSpacing);
				}
				using (var imguiFont = IMGUI_Fonts.Aquire())
				{
					imguiFont.PushFont(state.SelectedFont);
					imguiFont.PushFontSize(state.SelectedFontSize);

					TableRow_GroupInfo.Hotbutton_DynamicButton_Color bgcolor;
					TableRow_GroupInfo.Hotbutton_DynamicButton_Color txtcolor;
					E3.CharacterSettings.E3Hud_Hub_HotButtons_DynamicButtons_Colors.TryGetValue(buttonInfo.Name, out bgcolor);
					E3.CharacterSettings.E3Hud_Hub_HotButtons_DynamicButtons_Colors_Text.TryGetValue(buttonInfo.Name, out txtcolor);

					using (var buttonStyle = PushStyle.Aquire())
					{
						if (bgcolor != null)
						{
							var dcolor = bgcolor.colors;

							if (!(dcolor[0] == 0 && dcolor[0] == 0 && dcolor[0] == 0))
							{
								buttonStyle.PushStyleColor((int)ImGuiCol.Button, dcolor[0], dcolor[1], dcolor[2], dcolor[3]);

							}
						}
						if (txtcolor != null)
						{
							var dcolor = txtcolor.colors;
							if (!(dcolor[0] == 0 && dcolor[0] == 0 && dcolor[0] == 0))
							{
								buttonStyle.PushStyleColor((int)ImGuiCol.Text, dcolor[0], dcolor[1], dcolor[2], dcolor[3]);
							}
						}
						if (imgui_ButtonEx(buttonInfo.Name, state.ButtonSizeX, state.ButtonSizeY))
						{
							E3ImGUI.MQCommandQueue.Enqueue(buttonInfo.Command);
						}
					}
				}
				using (var popup = ImGUIPopUpContext.Aquire())
				{
					if (popup.BeginPopupContextItemPerf("Hub_HotButtonSettingsPopup", "##Hotbutton_settings-", counter, ImGuiPopupFlags.MouseButtonRight))
					{
						RenderHotbuttons_WindowSettings(state);
						RenderHotbuttons_ButtonColors(state, buttonInfo.Name);
					}
				}
				counter++;
			}
		}
		private static void RenderHotbuttons_SettingsHeader(string text)
		{
			using (var style = PushStyle.Aquire())
			{
				style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
				imgui_Text(text);
			}
		}
		/// <summary>
		/// Window-wide settings, shown at the top of every button's right-click menu.
		/// </summary>
		private static void RenderHotbuttons_WindowSettings(State_HotbuttonsWindow state)
		{
			using (var style = PushStyle.Aquire())
			{
				style.PushStyleColor((int)ImGuiCol.Text, 0.95f, 0.85f, 0.35f, 1.0f);
				RenderHudWindow_CommonMenuItems(state);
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
			RenderHotbuttons_SettingsHeader("Font");
			using (var combo = ImGUICombo.Aquire())
			{
				if (combo.BeginCombo("##Select_Font_for_HotWindow", state.SelectedFont))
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
			RenderHotbuttons_SettingsHeader("Font Size");
			string keyForInput = "##Hotbutton_Window_fontsize_set";
			imgui_SetNextItemWidth(100);
			if (imgui_InputInt(keyForInput, state.SelectedFontSize, 1, 20))
			{
				int updated = imgui_InputInt_Get(keyForInput);
				if (updated > 100) updated = 100;
				if (updated < 1) updated = 1;
				state.SelectedFontSize = updated;
				imgui_InputInt_Clear(keyForInput);
			}

			imgui_Separator();
			RenderHotbuttons_SettingsHeader("Alpha");
			keyForInput = "##Hotbutton_Window_alpha_set";
			imgui_SetNextItemWidth(100);
			if (imgui_InputInt(keyForInput, (int)(state.WindowAlpha * 255), 1, 20))
			{
				int updated = imgui_InputInt_Get(keyForInput);
				if (updated > 255) updated = 255;
				if (updated < 0) updated = 0;
				state.WindowAlpha = ((float)updated) / 255f;
				imgui_InputInt_Clear(keyForInput);
			}

			imgui_Separator();
			RenderHotbuttons_SettingsHeader("Button Width");
			keyForInput = "##Hotbutton_Window_buttonX_set";
			imgui_SetNextItemWidth(100);
			if (imgui_InputInt(keyForInput, (int)(state.ButtonSizeX), 1, 5))
			{
				int updated = imgui_InputInt_Get(keyForInput);
				if (updated > 200) updated = 200;
				if (updated < 20) updated = 20;
				state.ButtonSizeX = updated;
				imgui_InputInt_Clear(keyForInput);
			}

			imgui_Separator();
			RenderHotbuttons_SettingsHeader("Button Height");
			keyForInput = "##Hotbutton_Window_buttonY_set";
			imgui_SetNextItemWidth(100);
			if (imgui_InputInt(keyForInput, (int)(state.ButtonSizeY), 1, 5))
			{
				int updated = imgui_InputInt_Get(keyForInput);
				if (updated > 200) updated = 200;
				if (updated < 20) updated = 20;
				state.ButtonSizeY = updated;
				imgui_InputInt_Clear(keyForInput);
			}
		}
		/// <summary>
		/// Colors for the one button that was right-clicked.
		/// </summary>
		private static void RenderHotbuttons_ButtonColors(State_HotbuttonsWindow state, string buttonName)
		{
			imgui_Separator();
			RenderHotbuttons_SettingsHeader("Button Color");
			if (!E3.CharacterSettings.E3Hud_Hub_HotButtons_DynamicButtons_Colors.TryGetValue(buttonName, out var dcolorobj))
			{
				dcolorobj = new TableRow_GroupInfo.Hotbutton_DynamicButton_Color();
				dcolorobj.Name = buttonName;
				E3.CharacterSettings.E3Hud_Hub_HotButtons_DynamicButtons_Colors.Add(buttonName, dcolorobj);
			}
			if (imgui_ColorPicker4_Float("##Hotbutton_Window_Color_Set", dcolorobj.colors[0], dcolorobj.colors[1], dcolorobj.colors[2], dcolorobj.colors[3], 0))
			{
				float[] newColors = imgui_ColorPicker_GetRGBA_Float("##Hotbutton_Window_Color_Set");
				dcolorobj.colors[0] = newColors[0];
				dcolorobj.colors[1] = newColors[1];
				dcolorobj.colors[2] = newColors[2];
				dcolorobj.colors[3] = newColors[3];
				state.IsDirty = true;
			}

			RenderHotbuttons_SettingsHeader("Button Text Color");
			if (!E3.CharacterSettings.E3Hud_Hub_HotButtons_DynamicButtons_Colors_Text.TryGetValue(buttonName, out var dcolorobj_text))
			{
				dcolorobj_text = new TableRow_GroupInfo.Hotbutton_DynamicButton_Color();
				dcolorobj_text.Name = buttonName;
				E3.CharacterSettings.E3Hud_Hub_HotButtons_DynamicButtons_Colors_Text.Add(buttonName, dcolorobj_text);
			}
			if (imgui_ColorPicker4_Float("##Hotbutton_Window_Text_Color_Set", dcolorobj_text.colors[0], dcolorobj_text.colors[1], dcolorobj_text.colors[2], dcolorobj_text.colors[3], 0))
			{
				float[] newColors = imgui_ColorPicker_GetRGBA_Float("##Hotbutton_Window_Text_Color_Set");
				dcolorobj_text.colors[0] = newColors[0];
				dcolorobj_text.colors[1] = newColors[1];
				dcolorobj_text.colors[2] = newColors[2];
				dcolorobj_text.colors[3] = newColors[3];
				state.IsDirty = true;
			}
		}

	}
}
