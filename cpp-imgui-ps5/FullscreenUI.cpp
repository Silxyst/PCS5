// SPDX-FileCopyrightText: 2002-2026 PCSX2 Dev Team
// SPDX-License-Identifier: GPL-3.0+

#include "BuildVersion.h"
#include "CDVD/CDVDcommon.h"
#include "GS/Renderers/Common/GSDevice.h"
#include "GS/Renderers/Common/GSTexture.h"
#include "GS/GSCapture.h"
#include "Achievements.h"
#include "CDVD/CDVDdiscReader.h"
#include "GameList.h"
#include "Host.h"
#include "Host/AudioStream.h"
#include "INISettingsInterface.h"
#include "ImGui/FullscreenUI.h"
#include "ImGui/FullscreenUI_Internal.h"
#include "ImGui/ImGuiFullscreen.h"
#include "ImGui/ImGuiManager.h"
#include "ImGui/ImGuiOverlays.h"
#include "Input/InputManager.h"
#include "MTGS.h"
#include "Patch.h"
#include "SupportURLs.h"
#include "USB/USB.h"
#include "VMManager.h"
#include "ps2/BiosTools.h"

#include "common/Console.h"
#include "common/Error.h"
#include "common/FileSystem.h"
#include "common/Path.h"
#include "common/SettingsInterface.h"
#include "common/SmallString.h"
#include "common/StringUtil.h"
#include "common/Threading.h"

#include "SIO/Memcard/MemoryCardFile.h"
#include "SIO/Pad/Pad.h"
#include "SIO/Sio.h"

#include "IconsFontAwesome.h"
#include "IconsPromptFont.h"
#include "imgui.h"
#include "imgui_internal.h"

#include "fmt/chrono.h"

//////////////////////////////////////////////////////////////////////////
// Utility
//////////////////////////////////////////////////////////////////////////

TinyString FullscreenUI::TimeToPrintableString(time_t t)
{
	struct tm lt = {};
#ifdef _MSC_VER
	localtime_s(&lt, &t);
#else
	localtime_r(&t, &lt);
#endif

	TinyString ret;
#ifdef _WIN32
	wchar_t buf[65];
	pxAssert(std::size(buf) == ret.buffer_size());
	std::wcsftime(buf, std::size(buf), L"%c", &lt);
	ret.assign(StringUtil::WideStringToUTF8String(buf));
#else
	std::strftime(ret.data(), ret.buffer_size(), "%c", &lt);
	ret.update_size();
#endif
	return ret;
}

void FullscreenUI::GetStandardSelectionFooterText(SmallStringBase& dest, bool back_instead_of_cancel)
{
	if (IsGamepadInputSource())
	{
		const bool circleOK = ImGui::GetIO().ConfigNavSwapGamepadButtons;
		const auto glyphs = GetGamepadGlyphs();
		ImGuiFullscreen::CreateFooterTextString(
			dest,
			std::array{
				std::make_pair(glyphs.dpad_ud, FSUI_VSTR("Change Selection")),
				std::make_pair(glyphs.confirm(circleOK), FSUI_VSTR("Select")),
				std::make_pair(glyphs.cancel(circleOK), back_instead_of_cancel ? FSUI_VSTR("Back") : FSUI_VSTR("Cancel")),
			});
	}
	else
	{
		ImGuiFullscreen::CreateFooterTextString(
			dest, std::array{
					  std::make_pair(ICON_PF_ARROW_UP ICON_PF_ARROW_DOWN, FSUI_VSTR("Change Selection")),
					  std::make_pair(ICON_PF_ENTER, FSUI_VSTR("Select")),
					  std::make_pair(ICON_PF_ESC, back_instead_of_cancel ? FSUI_VSTR("Back") : FSUI_VSTR("Cancel")),
				  });
	}
}

void FullscreenUI::SetStandardSelectionFooterText(bool back_instead_of_cancel)
{
	SmallString text;
	GetStandardSelectionFooterText(text, back_instead_of_cancel);
	ImGuiFullscreen::SetFullscreenFooterText(text);
}

void ImGuiFullscreen::GetChoiceDialogHelpText(SmallStringBase& dest)
{
	FullscreenUI::GetStandardSelectionFooterText(dest, false);
}

void ImGuiFullscreen::GetFileSelectorHelpText(SmallStringBase& dest)
{
	if (IsGamepadInputSource())
	{
		const bool circleOK = ImGui::GetIO().ConfigNavSwapGamepadButtons;
		const bool swapNorthWest = ImGuiManager::IsGamepadNorthWestSwapped();
		const auto glyphs = GetGamepadGlyphs();
		ImGuiFullscreen::CreateFooterTextString(
			dest, std::array{
					  std::make_pair(glyphs.dpad_ud, FSUI_VSTR("Change Selection")),
					  std::make_pair(swapNorthWest ? glyphs.west : glyphs.north, FSUI_VSTR("Parent Directory")),
					  std::make_pair(glyphs.confirm(circleOK), FSUI_VSTR("Select")),
					  std::make_pair(glyphs.cancel(circleOK), FSUI_VSTR("Cancel")),
				  });
	}
	else
	{
		ImGuiFullscreen::CreateFooterTextString(
			dest,
			std::array{
				std::make_pair(ICON_PF_ARROW_UP ICON_PF_ARROW_DOWN, FSUI_VSTR("Change Selection")),
				std::make_pair(ICON_PF_BACKSPACE, FSUI_VSTR("Parent Directory")),
				std::make_pair(ICON_PF_ENTER, FSUI_VSTR("Select")),
				std::make_pair(ICON_PF_ESC, FSUI_VSTR("Cancel")),
			});
	}
}

void ImGuiFullscreen::GetInputDialogHelpText(SmallStringBase& dest)
{
	if (IsGamepadInputSource())
	{
		const bool circleOK = ImGui::GetIO().ConfigNavSwapGamepadButtons;
		const auto glyphs = GetGamepadGlyphs();
		CreateFooterTextString(dest, std::array{
										 std::make_pair(ICON_PF_KEYBOARD, FSUI_VSTR("Enter Value")),
										 std::make_pair(glyphs.confirm(circleOK), FSUI_VSTR("Select")),
										 std::make_pair(glyphs.cancel(circleOK), FSUI_VSTR("Cancel")),
									 });
	}
	else
	{
		CreateFooterTextString(dest, std::array{
										 std::make_pair(ICON_PF_KEYBOARD, FSUI_VSTR("Enter Value")),
										 std::make_pair(ICON_PF_ENTER, FSUI_VSTR("Select")),
										 std::make_pair(ICON_PF_ESC, FSUI_VSTR("Cancel")),
									 });
	}
}

void FullscreenUI::ApplyLayoutSettings(const SettingsInterface* bsi)
{
	ImGuiIO& io = ImGui::GetIO();
#define GET_SETTINGS_VALUE(type, section, key, default) \
	(bsi ? bsi->Get##type##Value(section, key, default) : Host::GetBase##type##SettingValue(section, key, default))

	SmallString swap_mode = GET_SETTINGS_VALUE(SmallString, "UI", "SwapOKFullscreenUI", "auto");

	// Check Nintendo Setting
	SmallString sdl2_nintendo_mode = GET_SETTINGS_VALUE(SmallString, "UI", "SDL2NintendoLayout", "false");
	// Check glyph preference
	SmallString glyph_mode = GET_SETTINGS_VALUE(SmallString, "UI", "FullscreenUIGlyphStyle", "auto");

	const auto parse_glyph_layout = [](const SmallString& mode) -> InputLayout {
		if (mode == "xbox")
			return InputLayout::Xbox;
		if (mode == "playstation")
			return InputLayout::Playstation;
		if (mode == "nintendo")
			return InputLayout::Nintendo;
		if (mode == "generic")
			return InputLayout::Generic;
		return InputLayout::Unknown;
	};

	InputManager::SetGamepadIconPreference(parse_glyph_layout(glyph_mode));

	const InputLayout layout = ImGuiFullscreen::GetGamepadLayout();

	if ((sdl2_nintendo_mode == "true" || sdl2_nintendo_mode == "auto") && layout == InputLayout::Nintendo)
	{
		// Apply
		ImGuiManager::SwapGamepadNorthWest(true);

		// Check swap_mode if A/B should also be swapped
		if (swap_mode == "auto")
		{
			io.ConfigNavSwapGamepadButtons = true;
			return;
		}
	}
	else
		ImGuiManager::SwapGamepadNorthWest(false);

	if (swap_mode == "true")
		io.ConfigNavSwapGamepadButtons = true;
	else if (swap_mode == "false")
		io.ConfigNavSwapGamepadButtons = false;
	else if (swap_mode == "auto")
	{
		// Check gamepad
		if (layout == InputLayout::Nintendo)
		{
			io.ConfigNavSwapGamepadButtons = true;
			return;
		}

		// Check language
		if (Host::LocaleCircleConfirm())
		{
			io.ConfigNavSwapGamepadButtons = true;
			return;
		}

		// Check BIOS
		SmallString bios_selection = GET_SETTINGS_VALUE(SmallString, "Filenames", "BIOS", "");

		if (bios_selection != "")
		{
			u32 bios_version, bios_region;
			std::string bios_description, bios_zone;
			if (IsBIOS(Path::Combine(EmuFolders::Bios, bios_selection).c_str(), bios_version, bios_description, bios_region, bios_zone))
			{
				// Japan, Asia, China
				if (bios_region == 0 || bios_region == 4 || bios_region == 6)
				{
					io.ConfigNavSwapGamepadButtons = true;
					return;
				}
			}
		}

		// X is confirm
		io.ConfigNavSwapGamepadButtons = false;
		return;
	}
	// Invalid setting
	else
		io.ConfigNavSwapGamepadButtons = false;
#undef GET_SETTINGS_VALUE
}

void FullscreenUI::LocaleChanged()
{
	ApplyLayoutSettings();
}

void FullscreenUI::GamepadLayoutChanged()
{
	ApplyLayoutSettings();
}

void FullscreenUI::AppearanceSettingsChanged()
{
	s_prefer_english_titles = Host::GetBaseBoolSettingValue("UI", "PreferEnglishGameList", false);
	s_show_favorite_icons = Host::GetBaseBoolSettingValue("UI", "ShowFavoriteIcons", true);
	s_show_custom_settings_icons = Host::GetBaseBoolSettingValue("UI", "ShowCustomSettingsIcons", true);
	s_ps5_mode = Host::GetBaseBoolSettingValue("UI", "FullscreenUIPS5Mode", true);
	s_ps5_dynamic_backdrop = Host::GetBaseBoolSettingValue("UI", "FullscreenUIPS5DynamicBackdrop", true);
	s_ps5_show_particles = Host::GetBaseBoolSettingValue("UI", "FullscreenUIPS5Particles", true);
	s_ps5_show_progress_card = Host::GetBaseBoolSettingValue("UI", "FullscreenUIPS5ShowProgressCard", true);
	s_ps5_tile_scale = std::clamp(Host::GetBaseFloatSettingValue("UI", "FullscreenUIPS5TileScale", 1.0f), 0.80f, 1.25f);
	s_ps5_accent_preset = Host::GetBaseStringSettingValue("UI", "FullscreenUIPS5Accent", "PS5Blue");
}

void FullscreenUI::GameListFavoriteChanged()
{
	s_game_list_needs_sort = true;
}

// When drawing an svg to a non-integer size, we get a padded texture.
// This function crops off this padding by setting the image UV for the draw.
// We currently only use integer sizes for images, but I wrote this before checking that.
void FullscreenUI::DrawSvgTexture(GSTexture* padded_texture, ImVec2 unpadded_size, const ImVec4& color)
{
	if (padded_texture != GetPlaceholderTexture().get())
	{
		const ImVec2 padded_size(padded_texture->GetWidth(), padded_texture->GetHeight());
		const ImVec2 uv1 = unpadded_size / padded_size;
		ImGui::ImageWithBg(reinterpret_cast<ImTextureID>(padded_texture->GetNativeHandle()), unpadded_size, ImVec2(0.0f, 0.0f), uv1,
			ImVec4(), color);
	}
	else
	{
		// The placeholder is rasterized at a fixed size, so use the full texture UVs.
		ImGui::ImageWithBg(reinterpret_cast<ImTextureID>(padded_texture->GetNativeHandle()), unpadded_size, ImVec2(0.0f, 0.0f),
			ImVec2(1.0f, 1.0f), ImVec4(), UIBackgroundTextColor);
	}
}

void FullscreenUI::DrawCachedSvgTexture(const std::string& path, ImVec2 size, SvgScaling mode)
{
	DrawSvgTexture(GetCachedSvgTexture(path, size, mode), size);
}

void FullscreenUI::DrawCachedSvgTextureAsync(const std::string& path, ImVec2 size, SvgScaling mode)
{
	DrawSvgTexture(GetCachedSvgTextureAsync(path, size, mode), size);
}

// p_unpadded_max should be equal to p_min + unpadded_size
void FullscreenUI::DrawListSvgTexture(ImDrawList* drawList, GSTexture* padded_texture, const ImVec2& p_min, const ImVec2& p_unpadded_max,
	ImU32 color)
{
	const ImVec2 unpadded_size = p_unpadded_max - p_min;
	if (padded_texture != GetPlaceholderTexture().get())
	{
		const ImVec2 padded_size(padded_texture->GetWidth(), padded_texture->GetHeight());
		const ImVec2 uv1 = unpadded_size / padded_size;
		drawList->AddImage(reinterpret_cast<ImTextureID>(padded_texture->GetNativeHandle()), p_min, p_unpadded_max, ImVec2(0.0f, 0.0f), uv1, color);
	}
	else
	{
		// The placeholder is rasterized at a fixed size, so use the full texture UVs.
		drawList->AddImage(reinterpret_cast<ImTextureID>(padded_texture->GetNativeHandle()), p_min, p_unpadded_max, ImVec2(0.0f, 0.0f),
			ImVec2(1.0f, 1.0f), ImGui::GetColorU32(UIBackgroundTextColor));
	}
}

//////////////////////////////////////////////////////////////////////////
// Main
//////////////////////////////////////////////////////////////////////////

bool FullscreenUI::Initialize()
{
	if (s_initialized)
		return true;

	if (s_tried_to_initialize)
		return false;

	ImGuiFullscreen::SetTheme(Host::GetBaseStringSettingValue("UI", "FullscreenUITheme", "PS5"));
	ImGuiFullscreen::UpdateLayoutScale();
	ImGuiFullscreen::UpdateFontScale();
	ApplyLayoutSettings();
	AppearanceSettingsChanged();

	if (!ImGuiFullscreen::Initialize("fullscreenui/placeholder.svg") || !LoadResources())
	{
		DestroyResources();
		ImGuiFullscreen::Shutdown(true);
		s_tried_to_initialize = true;
		return false;
	}

	s_initialized = true;
	s_hotkey_list_cache = InputManager::GetHotkeyList();
	MTGS::SetRunIdle(true);

	LoadCustomBackground();

	if (VMManager::HasValidVM())
	{
		UpdateGameDetails(VMManager::GetDiscPath(), VMManager::GetDiscSerial(), VMManager::GetTitle(s_prefer_english_titles), VMManager::GetDiscCRC(),
			VMManager::GetCurrentCRC());
	}
	else
	{
		const bool open_main_window = s_current_main_window == MainWindowType::None;
		if (open_main_window)
			ReturnToMainWindow();
	}

	ForceKeyNavEnabled();
	return true;
}

bool FullscreenUI::IsInitialized()
{
	return s_initialized;
}

void FullscreenUI::ReloadSvgResources()
{
	LoadSvgResources();
}

bool FullscreenUI::HasActiveWindow()
{
	return s_initialized && (s_current_main_window != MainWindowType::None || AreAnyDialogsOpen());
}

float FullscreenUI::GetBackgroundBlurScale()
{
	const bool blur = s_initialized && VMManager::HasValidVM() &&
	                  (s_current_main_window == MainWindowType::PauseMenu ||
						  s_current_main_window == MainWindowType::Settings ||
						  s_current_main_window == MainWindowType::Achievements ||
						  s_current_main_window == MainWindowType::Leaderboards ||
						  s_save_state_selector_open ||
						  ImGuiFullscreen::IsFileSelectorOpen() ||
						  ImGuiFullscreen::IsMessageBoxDialogOpen());

	// Keep the blur size consistent with the menus.
	return blur ? (0.5f / ImGuiFullscreen::g_layout_scale) : 0.0f;
}

bool FullscreenUI::AreAnyDialogsOpen()
{
	return (s_save_state_selector_open || s_about_window_open || s_cover_downloader_open ||
			s_achievements_login_open || s_input_binding_type != InputBindingInfo::Type::Unknown ||
			ImGuiFullscreen::IsChoiceDialogOpen() || ImGuiFullscreen::IsFileSelectorOpen());
}

void FullscreenUI::CheckForConfigChanges(const Pcsx2Config& old_config)
{
	if (!IsInitialized())
		return;

	ImGuiFullscreen::SetTheme(Host::GetBaseStringSettingValue("UI", "FullscreenUITheme", "PS5"));

	MTGS::RunOnGSThread([]() {
		LoadCustomBackground();
	});

	// If achievements got disabled, we might have the menu open...
	// That means we're going to be reaching achievement state.
	if (old_config.Achievements.Enabled && !EmuConfig.Achievements.Enabled)
	{
		// So, wait just in case.
		MTGS::RunOnGSThread([]() {
			if (s_current_main_window == MainWindowType::Achievements || s_current_main_window == MainWindowType::Leaderboards)
			{
				ReturnToPreviousWindow();
			}
		});
		MTGS::WaitGS(false, false, false);
	}

	if (old_config.FullpathToBios() != EmuConfig.FullpathToBios())
	{
		MTGS::RunOnGSThread([]() {
			ApplyLayoutSettings();
		});
	}
}

void FullscreenUI::OnVMStarted()
{
	if (!IsInitialized())
		return;

	MTGS::RunOnGSThread([]() {
		if (!IsInitialized())
			return;

		s_current_main_window = MainWindowType::None;
		QueueResetFocus(FocusResetType::WindowChanged);
	});
}

void FullscreenUI::OnVMDestroyed()
{
	if (!IsInitialized())
		return;

	MTGS::RunOnGSThread([]() {
		if (!IsInitialized())
			return;

		s_pause_menu_was_open = false;
		s_was_paused_on_quick_menu_open = false;
		s_current_pause_submenu = PauseSubMenu::None;
		ReturnToMainWindow();
	});
}

void FullscreenUI::OnVMResumed()
{
	if (!IsInitialized())
		return;

	MTGS::RunOnGSThread([]() {
		if (!IsInitialized())
			return;

		if (s_current_main_window == MainWindowType::PauseMenu ||
			s_current_main_window == MainWindowType::Settings ||
			s_current_main_window == MainWindowType::Achievements ||
			s_current_main_window == MainWindowType::Leaderboards)
		{
			s_current_main_window = MainWindowType::None;
			s_current_pause_submenu = PauseSubMenu::None;
			s_pause_menu_was_open = false;
			QueueResetFocus(FocusResetType::WindowChanged);
		}
	});
}

void FullscreenUI::GameChanged(std::string path, std::string serial, std::string title, u32 disc_crc, u32 crc)
{
	if (!IsInitialized())
		return;

	MTGS::RunOnGSThread([path = std::move(path), serial = std::move(serial), title = std::move(title), disc_crc, crc]() {
		if (!IsInitialized())
			return;

		UpdateGameDetails(std::move(path), std::move(serial), std::move(title), disc_crc, crc);
	});
}

void FullscreenUI::UpdateGameDetails(std::string path, std::string serial, std::string title, u32 disc_crc, u32 crc)
{
	if (!serial.empty())
		s_current_game_subtitle = fmt::format("{} / {:08X}", serial, crc);
	else
		s_current_game_subtitle = {};

	s_current_game_title = std::move(title);
	s_current_disc_serial = std::move(serial);
	s_current_disc_path = std::move(path);
	s_current_disc_crc = disc_crc;
}

void FullscreenUI::PauseForMenuOpen(bool set_pause_menu_open)
{
	s_was_paused_on_quick_menu_open = (VMManager::GetState() == VMState::Paused);
	if (Host::GetBoolSettingValue("UI", "PauseOnMenu", true) && !s_was_paused_on_quick_menu_open)
		Host::RunOnCPUThread([]() { VMManager::SetPaused(true); });

	s_pause_menu_was_open |= set_pause_menu_open;
}

void FullscreenUI::OpenPauseMenu()
{
	if (!VMManager::HasValidVM())
		return;

	if (SaveStateSelectorUI::IsOpen())
	{
		SaveStateSelectorUI::Close();
		return;
	}

	MTGS::RunOnGSThread([]() {
		if (!ImGuiManager::InitializeFullscreenUI() || s_current_main_window != MainWindowType::None)
			return;

		PauseForMenuOpen(true);
		ForceKeyNavEnabled();
		s_current_main_window = MainWindowType::PauseMenu;
		s_current_pause_submenu = PauseSubMenu::None;
		QueueResetFocus(FocusResetType::WindowChanged);
	});
}

void FullscreenUI::ClosePauseMenu()
{
	if (!IsInitialized() || !VMManager::HasValidVM())
		return;

	if (VMManager::GetState() == VMState::Paused && !s_was_paused_on_quick_menu_open)
		Host::RunOnCPUThread([]() { VMManager::SetPaused(false); });

	s_current_main_window = MainWindowType::None;
	s_current_pause_submenu = PauseSubMenu::None;
	s_pause_menu_was_open = false;
	QueueResetFocus(FocusResetType::WindowChanged);
}

void FullscreenUI::OpenPauseSubMenu(PauseSubMenu submenu)
{
	s_current_main_window = MainWindowType::PauseMenu;
	s_current_pause_submenu = submenu;
	QueueResetFocus(FocusResetType::WindowChanged);
}

void FullscreenUI::Shutdown(bool clear_state)
{
	if (clear_state)
	{
		CancelAllHddOperations();
		CloseSaveStateSelector();
		CloseCoverDownloaderWindow();
		s_cover_image_map.clear();
		s_game_list_sorted_entries = {};
		s_last_unsorted_entries = {};
		s_game_list_directories_cache = {};
		s_game_cheat_unlabelled_count = 0;
		s_enabled_game_cheat_cache = {};
		s_game_cheats_list = {};
		s_enabled_game_patch_cache = {};
		s_game_patch_list = {};
		s_graphics_adapter_list_cache = {};
		s_current_game_title = {};
		s_current_game_subtitle = {};
		s_current_disc_serial = {};
		s_current_disc_path = {};
		s_current_disc_crc = 0;

		s_current_main_window = MainWindowType::None;
		s_current_pause_submenu = PauseSubMenu::None;
		s_pause_menu_was_open = false;
		s_was_paused_on_quick_menu_open = false;
		s_about_window_open = false;
	}
	s_hotkey_list_cache = {};

	s_custom_background_texture.reset();
	s_custom_background_path.clear();
	s_custom_background_enabled = false;

	DestroyResources();
	ImGuiFullscreen::Shutdown(clear_state);
	s_initialized = false;
	s_tried_to_initialize = false;
}

void FullscreenUI::Render()
{
	if (!s_initialized)
		return;

	// see if background setting changed
	static std::string s_last_background_path;
	std::string current_path = Host::GetBaseStringSettingValue("UI", "FSUIBackgroundPath");
	if (s_last_background_path != current_path)
	{
		s_last_background_path = current_path;
		LoadCustomBackground();
	}

	for (std::unique_ptr<GSTexture>& tex : s_cleanup_textures)
		g_gs_device->Recycle(tex.release());
	s_cleanup_textures.clear();
	ImGuiFullscreen::UploadAsyncTextures();

	const bool in_game = VMManager::HasValidVM();
	if (in_game)
		ImGui::PushStyleColor(ImGuiCol_ModalWindowDimBg, MulAlpha(UIBackgroundColor, LAYOUT_MENU_BACKGROUND_OPACITY));

	ImGuiFullscreen::BeginLayout();

	const bool should_draw_background = (s_current_main_window == MainWindowType::Landing ||
		s_current_main_window == MainWindowType::StartGame ||
		s_current_main_window == MainWindowType::Exit ||
		s_current_main_window == MainWindowType::GameList ||
		s_current_main_window == MainWindowType::GameListSettings ||
		s_current_main_window == MainWindowType::Settings) &&
			!VMManager::HasValidVM() && s_custom_background_enabled && s_custom_background_texture;

	ImVec4 original_background_color;
	if (should_draw_background)
	{
		original_background_color = ImGuiFullscreen::UIBackgroundColor;
		DrawCustomBackground();
	}

	// Primed achievements must come first, because we don't want the pause screen to be behind them.
	if (s_current_main_window == MainWindowType::None && (EmuConfig.Achievements.Overlays || EmuConfig.Achievements.LBOverlays))
		Achievements::DrawGameOverlays();

	switch (s_current_main_window)
	{
		case MainWindowType::Landing:
			DrawLandingWindow();
			break;
		case MainWindowType::StartGame:
			DrawStartGameWindow();
			break;
		case MainWindowType::Exit:
			DrawExitWindow();
			break;
		case MainWindowType::GameList:
			DrawGameListWindow();
			break;
		case MainWindowType::GameListSettings:
			DrawGameListSettingsWindow();
			break;
		case MainWindowType::Settings:
			DrawSettingsWindow();
			break;
		case MainWindowType::PauseMenu:
			DrawPauseMenu(s_current_main_window);
			break;
		case MainWindowType::Achievements:
			Achievements::DrawAchievementsWindow();
			break;
		case MainWindowType::Leaderboards:
			Achievements::DrawLeaderboardsWindow();
			break;
		default:
			break;
	}

	if (s_save_state_selector_open)
	{
		if (s_save_state_selector_resuming)
			DrawResumeStateSelector();
		else
			DrawSaveStateSelector(s_save_state_selector_loading);
	}

	if (s_about_window_open)
		DrawAboutWindow();

	if (s_cover_downloader_open)
		DrawCoverDownloaderWindow();

	if (s_achievements_login_open || ImGui::IsPopupOpen("RetroAchievements"))
		DrawAchievementsLoginWindow();

	if (s_input_binding_type != InputBindingInfo::Type::Unknown)
		DrawInputBindingWindow();

	ImGuiFullscreen::EndLayout();

	if (in_game)
		ImGui::PopStyleColor();

	if (s_settings_changed.load(std::memory_order_relaxed))
	{
		Host::CommitBaseSettingChanges();
		Host::RunOnCPUThread([]() { VMManager::ApplySettings(); });
		s_settings_changed.store(false, std::memory_order_release);
	}
	if (s_game_settings_changed.load(std::memory_order_relaxed))
	{
		if (s_game_settings_interface)
		{
			Error error;
			s_game_settings_interface->RemoveEmptySections();

			if (!s_game_settings_interface->Save(&error))
			{
				ImGuiFullscreen::OpenInfoMessageDialog(
					FSUI_STR("Error"),
					fmt::format(FSUI_FSTR("An error occurred while saving game settings:\n{}"), error.GetDescription()));
			}

			if (s_game_settings_interface->IsEmpty())
			{
				if (FileSystem::FileExists(s_game_settings_interface->GetFileName().c_str()) &&
					!FileSystem::DeleteFilePath(s_game_settings_interface->GetFileName().c_str(), &error))
				{
					ImGuiFullscreen::OpenInfoMessageDialog(
						FSUI_STR("Error"), fmt::format(FSUI_FSTR("An error occurred while deleting empty game settings:\n{}"),
											   error.GetDescription()));
				}
			}

			if (VMManager::HasValidVM())
				Host::RunOnCPUThread([]() { VMManager::ReloadGameSettings(); });
		}
		GameList::SetCustomSettingsForPath(s_game_settings_entry->path, !s_game_settings_interface->IsEmpty());
		s_game_settings_changed.store(false, std::memory_order_release);
	}

	if (should_draw_background)
		ImGuiFullscreen::UIBackgroundColor = original_background_color;

	ImGuiFullscreen::ResetCloseMenuIfNeeded();
}

void FullscreenUI::InvalidateCoverCache()
{
	if (!IsInitialized())
		return;

	MTGS::RunOnGSThread([]() { s_cover_image_map.clear(); });
}

void FullscreenUI::ReturnToPreviousWindow()
{
	if (VMManager::HasValidVM() && s_pause_menu_was_open)
	{
		s_current_main_window = MainWindowType::PauseMenu;
		QueueResetFocus(FocusResetType::WindowChanged);
	}
	else
	{
		ReturnToMainWindow();
	}
}

void FullscreenUI::ReturnToMainWindow()
{
	ClosePauseMenu();

	if (VMManager::HasValidVM())
	{
		s_current_main_window = MainWindowType::None;
		return;
	}

	if (ShouldDefaultToGameList())
		SwitchToGameList();
	else
		SwitchToLanding();
}

bool FullscreenUI::LoadResources()
{
	return LoadSvgResources();
}

bool FullscreenUI::LoadSvgResources()
{
	s_banner_texture = LoadSvgTexture("icons/AppBanner.svg", LayoutScale(500.0f, 76.0f), SvgScaling::Fit);

	for (u32 i = static_cast<u32>(GameDatabaseSchema::Compatibility::Nothing);
		 i <= static_cast<u32>(GameDatabaseSchema::Compatibility::Perfect); i++)
	{
		s_game_compatibility_textures[i - 1] = LoadSvgTexture(fmt::format("icons/star-{}.svg", i - 1).c_str(), LayoutScale(64.0f, 16.0f), SvgScaling::Fit);
	}

	return true;
}

void FullscreenUI::DestroyResources()
{
	s_banner_texture.reset();
	for (auto& tex : s_game_compatibility_textures)
		tex.reset();
	for (auto& tex : s_cleanup_textures)
		g_gs_device->Recycle(tex.release());
}

//////////////////////////////////////////////////////////////////////////
// Utility
//////////////////////////////////////////////////////////////////////////

ImGuiFullscreen::FileSelectorFilters FullscreenUI::GetOpenFileFilters()
{
	return {"*.bin", "*.iso", "*.cue", "*.mdf", "*.chd", "*.cso", "*.zso", "*.gz", "*.elf", "*.irx", "*.gs", "*.gs.xz", "*.gs.zst", "*.dump"};
}

ImGuiFullscreen::FileSelectorFilters FullscreenUI::GetDiscImageFilters()
{
	return {"*.bin", "*.iso", "*.cue", "*.mdf", "*.chd", "*.cso", "*.zso", "*.gz"};
}

ImGuiFullscreen::FileSelectorFilters FullscreenUI::GetAudioFileFilters()
{
	return {"*.wav"};
}

ImGuiFullscreen::FileSelectorFilters FullscreenUI::GetImageFileFilters()
{
	return {"*.png", "*.jpg", "*.jpeg", "*.bmp"};
}

void FullscreenUI::DoVMInitialize(const VMBootParameters& boot_params, bool switch_to_landing_on_failure)
{
	auto hardcore_disable_callback = [switch_to_landing_on_failure](
											   std::string reason, VMBootRestartCallback restart_callback) {
		MTGS::RunOnGSThread([reason = std::move(reason),
								restart_callback = std::move(restart_callback),
								switch_to_landing_on_failure]() {
			const auto callback = [restart_callback = std::move(restart_callback),
									  switch_to_landing_on_failure](bool confirmed) {
				if (confirmed)
					Host::RunOnCPUThread(restart_callback);
				else if (switch_to_landing_on_failure)
					SwitchToLanding();
			};

			ImGuiFullscreen::OpenConfirmMessageDialog(
				Achievements::GetHardcoreModeDisableTitle(),
				Achievements::GetHardcoreModeDisableText(reason.c_str()),
				std::move(callback), true,
				fmt::format(ICON_FA_CHECK " {}", TRANSLATE_SV("Achievements", "Yes")),
				fmt::format(ICON_FA_XMARK " {}", TRANSLATE_SV("Achievements", "No")));
		});
	};

	auto done_callback = [switch_to_landing_on_failure](VMBootResult result, const Error& error) {
		if (result != VMBootResult::StartupSuccess)
		{
			ImGuiFullscreen::OpenInfoMessageDialog(
				FSUI_ICONSTR(ICON_FA_TRIANGLE_EXCLAMATION, "Startup Error"), error.GetDescription());

			if (switch_to_landing_on_failure)
				MTGS::RunOnGSThread(SwitchToLanding);

			return;
		}

		VMManager::SetState(VMState::Running);
	};

	VMManager::InitializeAsync(boot_params, std::move(hardcore_disable_callback), std::move(done_callback));
}

void FullscreenUI::DoStartPath(const std::string& path, std::optional<s32> state_index, std::optional<bool> fast_boot)
{
	VMBootParameters params;
	params.filename = path;
	params.state_index = state_index;
	params.fast_boot = fast_boot;

	// switch to nothing, we'll get brought back if init fails
	Host::RunOnCPUThread([params = std::move(params)]() {
		DoVMInitialize(std::move(params), false);
	});
}

void FullscreenUI::DoStartFile()
{
	auto callback = [](const std::string& path) {
		if (!path.empty())
			DoStartPath(path);

		CloseFileSelector();
	};

	OpenFileSelector(FSUI_ICONSTR(ICON_FA_FOLDER_OPEN, "Select Disc Image"), false, std::move(callback), GetOpenFileFilters());
}

void FullscreenUI::DoStartBIOS()
{
	Host::RunOnCPUThread([]() {
		if (VMManager::HasValidVM())
			return;

		VMBootParameters params;
		DoVMInitialize(std::move(params), true);
	});

	// switch to nothing, we'll get brought back if init fails
	s_current_main_window = MainWindowType::None;
}

void FullscreenUI::DoStartDisc(const std::string& drive)
{
	Host::RunOnCPUThread([drive]() {
		if (VMManager::HasValidVM())
			return;

		VMBootParameters params;
		params.filename = std::move(drive);
		params.source_type = CDVD_SourceType::Disc;
		DoVMInitialize(std::move(params), true);
	});
}

void FullscreenUI::DoStartDisc()
{
	std::vector<std::string> devices(GetOpticalDriveList());
	if (devices.empty())
	{
		ShowToast(ICON_FA_COMPACT_DISC, FSUI_STR("Could not find any CD/DVD-ROM devices. Please ensure you have a drive connected and sufficient "
												 "permissions to access it."));
		return;
	}

	// if there's only one, select it automatically
	if (devices.size() == 1)
	{
		DoStartDisc(devices.front());
		return;
	}

	ImGuiFullscreen::ChoiceDialogOptions options;
	for (std::string& drive : devices)
		options.emplace_back(std::move(drive), false);
	OpenChoiceDialog(
		FSUI_ICONSTR(ICON_FA_COMPACT_DISC, "Select Disc Drive"), false, std::move(options), [](s32, const std::string& path, bool) {
			DoStartDisc(path);
			CloseChoiceDialog();
		});
}

void FullscreenUI::DoToggleFrameLimit()
{
	Host::RunOnCPUThread([]() {
		if (!VMManager::HasValidVM())
			return;

		VMManager::SetLimiterMode(
			(VMManager::GetLimiterMode() != LimiterModeType::Unlimited) ? LimiterModeType::Unlimited : LimiterModeType::Nominal);
	});
}

void FullscreenUI::DoToggleSoftwareRenderer()
{
	Host::RunOnCPUThread([]() {
		if (!VMManager::HasValidVM())
			return;

		MTGS::ToggleSoftwareRendering();
	});
}

void FullscreenUI::RequestShutdown(bool save_state)
{
	ConfirmShutdownIfMemcardBusy([save_state](bool result) {
		if (result)
			DoShutdown(save_state);

		ClosePauseMenu();
	});
}

void FullscreenUI::DoShutdown(bool save_state)
{
	Host::RunOnCPUThread([save_state]() { Host::RequestVMShutdown(false, save_state, save_state); });
}

void FullscreenUI::RequestReset()
{
	ConfirmShutdownIfMemcardBusy([](bool result) {
		if (result)
			DoReset();

		ClosePauseMenu();
	});
}

void FullscreenUI::DoReset()
{
	Host::RunOnCPUThread([]() {
		if (!VMManager::HasValidVM())
			return;

		VMManager::Reset();
	});
}

void FullscreenUI::DoChangeDiscFromFile()
{
	auto callback = [](const std::string& path) {
		if (!path.empty())
		{
			if (!VMManager::IsDiscFileName(path))
			{
				ShowToast(ICON_FA_TRIANGLE_EXCLAMATION, fmt::format(FSUI_FSTR("{} is not a valid disc image."), Path::GetFileName(path)));
			}
			else
			{
				Host::RunOnCPUThread([path]() { VMManager::ChangeDisc(CDVD_SourceType::Iso, std::move(path)); });
			}
		}

		CloseFileSelector();
		ReturnToPreviousWindow();
		ClosePauseMenu();
	};

	OpenFileSelector(FSUI_ICONSTR(ICON_FA_COMPACT_DISC, "Select Disc Image"), false, std::move(callback), GetDiscImageFilters(),
		std::string(Path::GetDirectory(s_current_disc_path)));
}

void FullscreenUI::RequestChangeDisc()
{
	ConfirmShutdownIfMemcardBusy([](bool result) {
		if (result)
			DoChangeDiscFromFile();
		else
			ClosePauseMenu();
	});
}

void FullscreenUI::DoRequestExit()
{
	Host::RunOnCPUThread([]() { Host::RequestExitApplication(true); });
}

void FullscreenUI::DoDesktopMode()
{
	Host::RunOnCPUThread([]() { Host::RequestExitBigPicture(); });
}

void FullscreenUI::DoToggleFullscreen()
{
	Host::RunOnCPUThread([]() { Host::SetFullscreen(!Host::IsFullscreen()); });
}

void FullscreenUI::ConfirmShutdownIfMemcardBusy(std::function<void(bool)> callback)
{
	if (!MemcardBusy::IsBusy())
	{
		callback(true);
		return;
	}

	OpenConfirmMessageDialog(FSUI_ICONSTR(ICON_PF_MEMORY_CARD, "WARNING: Memory Card Busy"),
		FSUI_STR("Your memory card is still saving data.\n\n"
			"WARNING: Shutting down now can IRREVERSIBLY CORRUPT YOUR MEMORY CARD.\n\n"
			"You are strongly advised to select 'No' and let the save finish.\n\n"
			"Do you want to shutdown anyway and IRREVERSIBLY CORRUPT YOUR MEMORY CARD?"),
		std::move(callback), false);
}

bool FullscreenUI::ShouldDefaultToGameList()
{
	return s_ps5_mode || Host::GetBaseBoolSettingValue("UI", "FullscreenUIDefaultToGameList", false);
}

//////////////////////////////////////////////////////////////////////////
// Custom Background
//////////////////////////////////////////////////////////////////////////

void FullscreenUI::LoadCustomBackground()
{
	std::string path = Host::GetBaseStringSettingValue("UI", "FSUIBackgroundPath");

	if (path.empty())
	{
		s_custom_background_texture.reset();
		s_custom_background_path.clear();
		s_custom_background_enabled = false;
		return;
	}

	if (s_custom_background_path == path && s_custom_background_texture)
	{
		s_custom_background_enabled = true;
		return;
	}

	if (!Path::IsAbsolute(path))
		path = Path::Combine(EmuFolders::DataRoot, path);

	if (!FileSystem::FileExists(path.c_str()))
	{
		Console.Warning("Custom background file not found: %s", path.c_str());
		s_custom_background_texture.reset();
		s_custom_background_path.clear();
		s_custom_background_enabled = false;
		return;
	}

	if (StringUtil::EndsWithNoCase(path, ".gif"))
	{
		Console.Warning("GIF files aren't supported as backgrounds: %s", path.c_str());
		s_custom_background_texture.reset();
		s_custom_background_path.clear();
		s_custom_background_enabled = false;
		return;
	}

	if (StringUtil::EndsWithNoCase(path, ".webp"))
	{
		Console.Warning("WebP files aren't supported as backgrounds: %s", path.c_str());
		s_custom_background_texture.reset();
		s_custom_background_path.clear();
		s_custom_background_enabled = false;
		return;
	}

	s_custom_background_texture = LoadTexture(path.c_str());
	if (s_custom_background_texture)
	{
		s_custom_background_path = std::move(path);
		s_custom_background_enabled = true;
	}
	else
	{
		Console.Error("Failed to load custom background: %s", path.c_str());
		s_custom_background_path.clear();
		s_custom_background_enabled = false;
	}
}

void FullscreenUI::DrawCustomBackground()
{
	if (!s_custom_background_enabled || !s_custom_background_texture)
		return;

	const ImGuiIO& io = ImGui::GetIO();
	const ImVec2 display_size = io.DisplaySize;

	const u8 alpha = static_cast<u8>(Host::GetBaseFloatSettingValue("UI", "FSUIBackgroundOpacity", 100.0f) * 2.55f);
	const std::string mode = Host::GetBaseStringSettingValue("UI", "FSUIBackgroundMode", "fit");

	const float tex_width = static_cast<float>(s_custom_background_texture->GetWidth());
	const float tex_height = static_cast<float>(s_custom_background_texture->GetHeight());

	// Override the UIBackgroundColor that windows use
	// We need to make windows transparent so our background image shows through
	const ImVec4 transparent_bg = ImVec4(UIBackgroundColor.x, UIBackgroundColor.y, UIBackgroundColor.z, 0.0f);
	ImGuiFullscreen::UIBackgroundColor = transparent_bg;

	ImDrawList* bg_draw_list = ImGui::GetBackgroundDrawList();
	const ImU32 col = IM_COL32(255, 255, 255, alpha);
	const ImTextureID tex_id = reinterpret_cast<ImTextureID>(s_custom_background_texture->GetNativeHandle());

	if (mode == "stretch")
	{
		// stretch to fill entire display (ignores aspect ratio)
		bg_draw_list->AddImage(tex_id, ImVec2(0.0f, 0.0f), display_size, ImVec2(0.0f, 0.0f), ImVec2(1.0f, 1.0f), col);
	}
	else if (mode == "fill")
	{
		// Fill display while preserving aspect ratio (could crop edges)
		const float display_aspect = display_size.x / display_size.y;
		const float tex_aspect = tex_width / tex_height;

		float scale;
		if (tex_aspect > display_aspect)
		{
			// Image is wider scale to height and crop sides
			scale = display_size.y / tex_height;
		}
		else
		{
			// Image is taller scale to width and crop top/bottom
			scale = display_size.x / tex_width;
		}

		const float scaled_width = tex_width * scale;
		const float scaled_height = tex_height * scale;
		const float offset_x = (display_size.x - scaled_width) * 0.5f;
		const float offset_y = (display_size.y - scaled_height) * 0.5f;

		bg_draw_list->AddImage(tex_id,
			ImVec2(offset_x, offset_y),
			ImVec2(offset_x + scaled_width, offset_y + scaled_height),
			ImVec2(0.0f, 0.0f), ImVec2(1.0f, 1.0f), col);
	}
	else if (mode == "center")
	{
		// Center image at original size
		const float offset_x = (display_size.x - tex_width) * 0.5f;
		const float offset_y = (display_size.y - tex_height) * 0.5f;

		bg_draw_list->AddImage(tex_id,
			ImVec2(offset_x, offset_y),
			ImVec2(offset_x + tex_width, offset_y + tex_height),
			ImVec2(0.0f, 0.0f), ImVec2(1.0f, 1.0f), col);
	}
	else if (mode == "tile")
	{
		// Tile image across entire display
		// If the image is extremely small, this approach can generate millions of quads
		// and overflow the backend stream buffer (e.g. Vulkan assertion in VKStreamBuffer).
		// Since we cannot switch ImGui's sampler to wrap (yet), clamp the maximum number of quads
		constexpr int MAX_TILE_QUADS = 16384;

		float tile_width = tex_width;
		float tile_height = tex_height;
		int tiles_x = static_cast<int>(std::ceil(display_size.x / tile_width));
		int tiles_y = static_cast<int>(std::ceil(display_size.y / tile_height));

		const int total_tiles = tiles_x * tiles_y;
		if (total_tiles > MAX_TILE_QUADS)
		{
			const float scale = std::sqrt(static_cast<float>(total_tiles) / static_cast<float>(MAX_TILE_QUADS));
			tile_width *= scale;
			tile_height *= scale;
			tiles_x = static_cast<int>(std::ceil(display_size.x / tile_width));
			tiles_y = static_cast<int>(std::ceil(display_size.y / tile_height));
		}

		for (int y = 0; y < tiles_y; y++)
		{
			for (int x = 0; x < tiles_x; x++)
			{
				const float tile_x = static_cast<float>(x) * tile_width;
				const float tile_y = static_cast<float>(y) * tile_height;
				const float tile_max_x = std::min(tile_x + tile_width, display_size.x);
				const float tile_max_y = std::min(tile_y + tile_height, display_size.y);

				// get uvs for partial tiles at edges
				const float uv_max_x = (tile_max_x - tile_x) / tile_width;
				const float uv_max_y = (tile_max_y - tile_y) / tile_height;

				bg_draw_list->AddImage(tex_id,
					ImVec2(tile_x, tile_y),
					ImVec2(tile_max_x, tile_max_y),
					ImVec2(0.0f, 0.0f), ImVec2(uv_max_x, uv_max_y), col);
			}
		}
	}
	else // "fit" or default
	{
		// Fit on screen while preserving aspect ratio (no cropping)
		const float display_aspect = display_size.x / display_size.y;
		const float tex_aspect = tex_width / tex_height;

		float scale;
		if (tex_aspect > display_aspect)
		{
			// Image is wider than display
			scale = display_size.x / tex_width;
		}
		else
		{
			// Image is taller than display
			scale = display_size.y / tex_height;
		}

		const float scaled_width = tex_width * scale;
		const float scaled_height = tex_height * scale;
		const float offset_x = (display_size.x - scaled_width) * 0.5f;
		const float offset_y = (display_size.y - scaled_height) * 0.5f;

		bg_draw_list->AddImage(tex_id,
			ImVec2(offset_x, offset_y),
			ImVec2(offset_x + scaled_width, offset_y + scaled_height),
			ImVec2(0.0f, 0.0f), ImVec2(1.0f, 1.0f), col);
	}
}

//////////////////////////////////////////////////////////////////////////
// Landing Window
//////////////////////////////////////////////////////////////////////////

void FullscreenUI::SwitchToLanding()
{
	s_current_main_window = MainWindowType::Landing;
	QueueResetFocus(FocusResetType::WindowChanged);
}

void FullscreenUI::DrawLandingTemplate(ImVec2* menu_pos, ImVec2* menu_size)
{
	const ImGuiIO& io = ImGui::GetIO();
	const ImVec2 heading_size =
		ImVec2(io.DisplaySize.x, GetLineHeight(g_large_font) +
									 (LayoutScale(LAYOUT_MENU_BUTTON_Y_PADDING) * 2.0f) + LayoutScale(2.0f));
	*menu_pos = ImVec2(0.0f, heading_size.y);
	*menu_size = ImVec2(io.DisplaySize.x, io.DisplaySize.y - heading_size.y - LayoutScale(LAYOUT_FOOTER_HEIGHT));

	if (BeginFullscreenWindow(ImVec2(0.0f, 0.0f), heading_size, "landing_heading", UIPrimaryColor))
	{
		const std::pair<ImFont*, float> heading_font = g_large_font;
		ImDrawList* const dl = ImGui::GetWindowDrawList();
		SmallString heading_str;

		ImGui::PushFont(heading_font.first, heading_font.second);
		ImGui::PushStyleColor(ImGuiCol_Text, UIPrimaryTextColor);

		// draw branding
		{
			const ImVec2 logo_pos = LayoutScale(LAYOUT_MENU_BUTTON_X_PADDING, LAYOUT_MENU_BUTTON_Y_PADDING);
			const ImVec2 logo_size = LayoutScale(LAYOUT_MENU_BUTTON_HEIGHT_NO_SUMMARY, LAYOUT_MENU_BUTTON_HEIGHT_NO_SUMMARY);
			dl->AddImage(reinterpret_cast<ImTextureID>(GetCachedTexture("icons/AppIconLarge.png")->GetNativeHandle()),
				logo_pos, logo_pos + logo_size);
			const ImVec2 branding_pos(logo_pos.x + logo_size.x + LayoutScale(LAYOUT_MENU_BUTTON_X_PADDING), logo_pos.y);
			ImGuiFullscreen::AddTextWithShadow(dl, heading_font, branding_pos, ImGui::GetColorU32(ImGuiCol_Text), "PCSX2");
		}

		// draw time
		ImVec2 time_pos;
		{
			// Waiting on (apple)clang support for P0355R7
			// Migrate to std::chrono::current_zone and zoned_time then
			const auto utc_now = std::chrono::system_clock::now();
			const auto utc_time_t = std::chrono::system_clock::to_time_t(utc_now);
			std::tm tm_local = {};
#ifdef _MSC_VER
			localtime_s(&tm_local, &utc_time_t);
#else
			localtime_r(&utc_time_t, &tm_local);
#endif

#ifdef _WIN32
			wchar_t buf[256];
			std::wcsftime(buf, std::size(buf), L"%X", &tm_local);
			heading_str.assign(StringUtil::WideStringToUTF8String(buf));
#else
			char buf[256];
			std::strftime(buf, std::size(buf), "%X", &tm_local);
			heading_str.assign(buf);
#endif

			const ImVec2 time_size = heading_font.first->CalcTextSizeA(heading_font.second, FLT_MAX, 0.0f, heading_str.c_str());
			time_pos = ImVec2(heading_size.x - LayoutScale(LAYOUT_MENU_BUTTON_X_PADDING) - time_size.x,
				LayoutScale(LAYOUT_MENU_BUTTON_Y_PADDING));
			ImGuiFullscreen::AddTextWithShadow(
				dl, heading_font, time_pos, ImGui::GetColorU32(ImGuiCol_Text), heading_str.c_str(), heading_str.end_ptr());
			ImGui::RenderTextClipped(time_pos, time_pos + time_size, heading_str.c_str(), heading_str.end_ptr(), &time_size);
		}

		// draw achievements info
		if (Achievements::IsActive())
		{
			const auto lock = Achievements::GetLock();
			const char* username = Achievements::GetLoggedInUserName();
			if (username)
			{
				const ImVec2 name_size = heading_font.first->CalcTextSizeA(heading_font.second, FLT_MAX, 0.0f, username);
				const ImVec2 name_pos =
					ImVec2(time_pos.x - name_size.x - LayoutScale(LAYOUT_MENU_BUTTON_X_PADDING), time_pos.y);
				ImGuiFullscreen::AddTextWithShadow(dl, heading_font, name_pos, ImGui::GetColorU32(ImGuiCol_Text), username, nullptr);
				ImGui::RenderTextClipped(name_pos, name_pos + name_size, username, nullptr, &name_size);

				// TODO: should we cache this? heap allocations bad...
				std::string badge_path = Achievements::GetLoggedInUserBadgePath();
				if (!badge_path.empty()) [[likely]]
				{
					const ImVec2 badge_size =
						LayoutScale(LAYOUT_MENU_BUTTON_HEIGHT_NO_SUMMARY, LAYOUT_MENU_BUTTON_HEIGHT_NO_SUMMARY);
					const ImVec2 badge_pos =
						ImVec2(name_pos.x - badge_size.x - LayoutScale(LAYOUT_MENU_BUTTON_X_PADDING), time_pos.y);

					dl->AddImage(reinterpret_cast<ImTextureID>(GetCachedTextureAsync(badge_path)->GetNativeHandle()),
						badge_pos, badge_pos + badge_size);
				}
			}
		}

		ImGui::PopStyleColor();
		ImGui::PopFont();
	}
	EndFullscreenWindow();
}

void FullscreenUI::DrawLandingWindow()
{
	ImVec2 menu_pos, menu_size;
	DrawLandingTemplate(&menu_pos, &menu_size);

	ImGui::PushStyleColor(ImGuiCol_Text, UIBackgroundTextColor);

	if (BeginHorizontalMenu("landing_window", menu_pos, menu_size, 4))
	{
		ResetFocusHere();

		if (HorizontalMenuSvgItem("fullscreenui/media-cdrom.svg", FSUI_CSTR("Game List"),
				FSUI_CSTR("Launch a game from images scanned from your game directories.")))
		{
			SwitchToGameList();
		}

		if (HorizontalMenuSvgItem("fullscreenui/start-game.svg", FSUI_CSTR("Start Game"),
				FSUI_CSTR("Launch a game from a file, disc, or starts the console without any disc inserted.")))
		{
			s_current_main_window = MainWindowType::StartGame;
			QueueResetFocus(FocusResetType::WindowChanged);
		}

		if (HorizontalMenuSvgItem("fullscreenui/applications-system.svg", FSUI_CSTR("Settings"),
				FSUI_CSTR("Changes settings for the application.")))
		{
			SwitchToSettings();
		}

		if (HorizontalMenuSvgItem("fullscreenui/exit.svg", FSUI_CSTR("Exit"),
				FSUI_CSTR("Return to desktop mode, or exit the application.")) ||
			(!AreAnyDialogsOpen() && WantsToCloseMenu()))
		{
			s_current_main_window = MainWindowType::Exit;
			QueueResetFocus(FocusResetType::WindowChanged);
		}
	}
	ImGui::PopStyleColor();

	if (ImGui::Shortcut(ImGuiKey_GamepadBack) || ImGui::Shortcut(ImGuiKey_F1))
		OpenAboutWindow();
	if (ImGui::Shortcut(ImGuiKey_NavGamepadContextMenu) || ImGui::Shortcut(ImGuiKey_Space))
		SwitchToGameList();
	else if (ImGui::Shortcut(ImGuiKey_NavGamepadMenu) || ImGui::Shortcut(ImGuiKey_F11))
		DoToggleFullscreen();

	EndHorizontalMenu();

	if (IsGamepadInputSource())
	{
		const bool circleOK = ImGui::GetIO().ConfigNavSwapGamepadButtons;
		const bool swapNorthWest = ImGuiManager::IsGamepadNorthWestSwapped();
		const auto glyphs = GetGamepadGlyphs();
		SetFullscreenFooterText(std::array{
			std::make_pair(glyphs.select, FSUI_VSTR("About")),
			std::make_pair(glyphs.dpad_lr, FSUI_VSTR("Navigate")),
			std::make_pair(swapNorthWest ? glyphs.west : glyphs.north, FSUI_VSTR("Game List")),
			std::make_pair(swapNorthWest ? glyphs.north : glyphs.west, FSUI_VSTR("Toggle Fullscreen")),
			std::make_pair(glyphs.confirm(circleOK), FSUI_VSTR("Select")),
			std::make_pair(glyphs.cancel(circleOK), FSUI_VSTR("Exit")),
		});
	}
	else
	{
		SetFullscreenFooterText(std::array{
			std::make_pair(ICON_PF_F1, FSUI_VSTR("About")),
			std::make_pair(ICON_PF_F11, FSUI_VSTR("Toggle Fullscreen")),
			std::make_pair(ICON_PF_ARROW_LEFT ICON_PF_ARROW_RIGHT, FSUI_VSTR("Navigate")),
			std::make_pair(ICON_PF_SPACE, FSUI_VSTR("Game List")),
			std::make_pair(ICON_PF_ENTER, FSUI_VSTR("Select")),
			std::make_pair(ICON_PF_ESC, FSUI_VSTR("Exit")),
		});
	}
}

void FullscreenUI::DrawStartGameWindow()
{
	ImVec2 menu_pos, menu_size;
	DrawLandingTemplate(&menu_pos, &menu_size);

	ImGui::PushStyleColor(ImGuiCol_Text, UIBackgroundTextColor);

	if (BeginHorizontalMenu("start_game_window", menu_pos, menu_size, 4))
	{
		ResetFocusHere();

		if (HorizontalMenuSvgItem("fullscreenui/start-file.svg", FSUI_CSTR("Start File"),
				FSUI_CSTR("Launch a game by selecting a file/disc image.")))
		{
			DoStartFile();
		}

		if (HorizontalMenuSvgItem("fullscreenui/drive-cdrom.svg", FSUI_CSTR("Start Disc"),
				FSUI_CSTR("Start a game from a disc in your PC's DVD drive.")))
		{
			DoStartDisc();
		}

		if (HorizontalMenuSvgItem("fullscreenui/start-bios.svg", FSUI_CSTR("Start BIOS"),
				FSUI_CSTR("Start the console without any disc inserted.")))
		{
			DoStartBIOS();
		}

		if (HorizontalMenuSvgItem("fullscreenui/back-icon.svg", FSUI_CSTR("Back"),
				FSUI_CSTR("Return to the previous menu.")) ||
			(!AreAnyDialogsOpen() && WantsToCloseMenu()))
		{
			s_current_main_window = MainWindowType::Landing;
			QueueResetFocus(FocusResetType::WindowChanged);
		}
	}

	ImGui::PopStyleColor();

	if (ImGui::Shortcut(ImGuiKey_NavGamepadMenu) || ImGui::Shortcut(ImGuiKey_F1))
		OpenSaveStateSelector(true);

	EndHorizontalMenu();

	if (IsGamepadInputSource())
	{
		const bool circleOK = ImGui::GetIO().ConfigNavSwapGamepadButtons;
		const bool swapNorthWest = ImGuiManager::IsGamepadNorthWestSwapped();
		const auto glyphs = GetGamepadGlyphs();
		SetFullscreenFooterText(std::array{
			std::make_pair(glyphs.dpad_lr, FSUI_VSTR("Navigate")),
			std::make_pair(swapNorthWest ? glyphs.north : glyphs.west, FSUI_VSTR("Load Global State")),
			std::make_pair(glyphs.confirm(circleOK), FSUI_VSTR("Select")),
			std::make_pair(glyphs.cancel(circleOK), FSUI_VSTR("Back")),
		});
	}
	else
	{
		SetFullscreenFooterText(std::array{
			std::make_pair(ICON_PF_ARROW_LEFT ICON_PF_ARROW_RIGHT, FSUI_VSTR("Navigate")),
			std::make_pair(ICON_PF_F1, FSUI_VSTR("Load Global State")),
			std::make_pair(ICON_PF_ENTER, FSUI_VSTR("Select")),
			std::make_pair(ICON_PF_ESC, FSUI_VSTR("Back")),
		});
	}
}

void FullscreenUI::DrawExitWindow()
{
	ImVec2 menu_pos, menu_size;
	DrawLandingTemplate(&menu_pos, &menu_size);

	ImGui::PushStyleColor(ImGuiCol_Text, UIBackgroundTextColor);

	if (BeginHorizontalMenu("exit_window", menu_pos, menu_size, (Host::InNoGUIMode()) ? 2 : 3))
	{
		ResetFocusHere();

		if (HorizontalMenuSvgItem("fullscreenui/back-icon.svg", FSUI_CSTR("Back"),
				FSUI_CSTR("Return to the previous menu.")) ||
			WantsToCloseMenu())
		{
			s_current_main_window = MainWindowType::Landing;
			QueueResetFocus(FocusResetType::WindowChanged);
		}

		if (HorizontalMenuSvgItem("fullscreenui/exit.svg", FSUI_CSTR("Exit PCSX2"),
				FSUI_CSTR("Completely exits the application, returning you to your desktop.")))
		{
			DoRequestExit();
		}

		if (!Host::InNoGUIMode())
		{
			if (HorizontalMenuSvgItem("fullscreenui/desktop-mode.svg", FSUI_CSTR("Desktop Mode"),
					FSUI_CSTR("Exits Big Picture mode, returning to the desktop interface.")))
			{
				DoDesktopMode();
			}
		}
	}
	EndHorizontalMenu();

	ImGui::PopStyleColor();

	if (IsGamepadInputSource())
	{
		const bool circleOK = ImGui::GetIO().ConfigNavSwapGamepadButtons;
		const auto glyphs = GetGamepadGlyphs();
		SetFullscreenFooterText(std::array{
			std::make_pair(glyphs.dpad_lr, FSUI_VSTR("Navigate")),
			std::make_pair(glyphs.confirm(circleOK), FSUI_VSTR("Select")),
			std::make_pair(glyphs.cancel(circleOK), FSUI_VSTR("Back")),
		});
	}
	else
	{
		SetFullscreenFooterText(std::array{
			std::make_pair(ICON_PF_ARROW_LEFT ICON_PF_ARROW_RIGHT, FSUI_VSTR("Navigate")),
			std::make_pair(ICON_PF_ENTER, FSUI_VSTR("Select")),
			std::make_pair(ICON_PF_ESC, FSUI_VSTR("Back")),
		});
	}
}

static void DrawShadowedText(
	ImDrawList* dl, std::pair<ImFont*, float> font, const ImVec2& pos, u32 col, const char* text, const char* text_end = nullptr, float wrap_width = 0.0f)
{
	ImGuiFullscreen::AddTextWithShadow(dl, font, pos, col, text, text_end, wrap_width);
}

void FullscreenUI::DrawPauseMenu(MainWindowType type)
{
	if (s_ps5_mode)
	{
		DrawPS5ControlCenter(type);
		return;
	}

	ImDrawList* dl = ImGui::GetBackgroundDrawList();
	const ImVec2 display_size(ImGui::GetIO().DisplaySize);
	const ImU32 text_color = IM_COL32(UIBackgroundTextColor.x * 255, UIBackgroundTextColor.y * 255, UIBackgroundTextColor.z * 255, 255);
	const float padding = LayoutScale(8.0f);
	const float spacing = LayoutScale(2.0f);
	const float title_height = GetLineHeight(g_large_font);
	const float summary_height = GetLineHeight(g_medium_font);
	const ImVec2 image_size(LayoutScale(48.0f, 72.0f));
	float header_height = std::max(image_size.y, title_height + summary_height * 2.0f + spacing * 2.0f) + padding * 2.0f;

	// title info
	{
		const std::string_view path_string(Path::GetFileName(s_current_disc_path));

		const ImVec2 title_pos(padding + image_size.x + LayoutScale(12.0f), padding);
		const ImVec2 path_pos(title_pos.x, title_pos.y + title_height + spacing);
		const ImVec2 subtitle_pos(title_pos.x,
			(path_string.empty() ? title_pos.y + title_height : path_pos.y + summary_height) + spacing);

		std::string rich_presence;
		{
			const auto lock = Achievements::GetLock();
			if (Achievements::IsActive())
				rich_presence = Achievements::GetRichPresenceString();
		}

		const float wrap_width = LayoutScale(350.0f);
		const ImVec2 rp_pos(title_pos.x, subtitle_pos.y + summary_height + spacing);
		if (!rich_presence.empty())
		{
			const ImVec2 rp_size = g_medium_font.first->CalcTextSizeA(g_medium_font.second, std::numeric_limits<float>::max(),
				wrap_width, rich_presence.data(), rich_presence.data() + rich_presence.length());
			header_height = std::max(header_height, rp_pos.y + rp_size.y + padding);
		}

		dl->AddRectFilled(ImVec2(0.0f, header_height), display_size,
			ImGui::GetColorU32(MulAlpha(UIBackgroundColor, LAYOUT_MENU_BACKGROUND_OPACITY)));
		dl->AddRectFilled(ImVec2(0.0f, 0.0f), ImVec2(display_size.x, header_height),
			ImGui::GetColorU32(ModAlpha(UIBackgroundColor, 0.90f)));

		DrawShadowedText(dl, g_large_font, title_pos, text_color, s_current_game_title.c_str());
		if (!path_string.empty())
		{
			DrawShadowedText(dl, g_medium_font, path_pos, text_color, path_string.data(), path_string.data() + path_string.length());
		}
		DrawShadowedText(dl, g_medium_font, subtitle_pos, text_color, s_current_game_subtitle.c_str());
		if (!rich_presence.empty())
		{
			DrawShadowedText(dl, g_medium_font, rp_pos, text_color, rich_presence.data(),
				rich_presence.data() + rich_presence.length(), wrap_width);
		}

		const ImVec2 image_min(padding, padding);
		const ImVec2 image_max(image_min + image_size);
		{
			auto lock = GameList::GetLock();

			const GameList::Entry* entry = GameList::GetEntryForPath(s_current_disc_path.c_str());
			if (entry)
				DrawGameCover(entry, dl, image_min, image_max);
			else
				DrawFallbackCover(dl, image_min, image_max);
		}
	}

	// current time / play time
	{
		char buf[256];
		struct tm ltime;
		const std::time_t ctime(std::time(nullptr));
#ifdef _MSC_VER
		localtime_s(&ltime, &ctime);
#else
		localtime_r(&ctime, &ltime);
#endif
		std::strftime(buf, sizeof(buf), "%X", &ltime);

		const ImVec2 time_size(g_large_font.first->CalcTextSizeA(g_large_font.second, std::numeric_limits<float>::max(), -1.0f, buf));
		const ImVec2 time_pos(display_size.x - padding - time_size.x, padding);
		DrawShadowedText(dl, g_large_font, time_pos, text_color, buf);

		if (!s_current_disc_serial.empty())
		{
			const std::time_t cached_played_time = GameList::GetCachedPlayedTimeForSerial(s_current_disc_serial);
			const std::time_t session_time = static_cast<std::time_t>(VMManager::GetSessionPlayedTime());
			const std::string played_time_str(GameList::FormatTimespan(cached_played_time + session_time, true));
			const std::string session_time_str(GameList::FormatTimespan(session_time, true));

			SmallString buf;
			buf.format(FSUI_FSTR("This Session: {}"), session_time_str);
			const ImVec2 session_size(g_medium_font.first->CalcTextSizeA(g_medium_font.second, std::numeric_limits<float>::max(), -1.0f, buf));
			const ImVec2 session_pos(
				display_size.x - padding - session_size.x, time_pos.y + time_size.y + spacing);
			DrawShadowedText(dl, g_medium_font, session_pos, text_color, buf);

			buf.format(FSUI_FSTR("All Time: {}"), played_time_str);
			const ImVec2 total_size(g_medium_font.first->CalcTextSizeA(g_medium_font.second, std::numeric_limits<float>::max(), -1.0f, buf));
			const ImVec2 total_pos(
				display_size.x - padding - total_size.x, session_pos.y + session_size.y + spacing);
			DrawShadowedText(dl, g_medium_font, total_pos, text_color, buf);
		}
	}

	const PauseSubMenu submenu = s_current_pause_submenu;
	const ImVec2 window_size(LayoutScale(submenu == PauseSubMenu::None ? 350.0f : 500.0f),
		std::max(1.0f, display_size.y - header_height - LayoutScale(LAYOUT_FOOTER_HEIGHT)));
	const ImVec2 window_pos(0.0f, header_height);
	const bool is_capturing = GSCapture::IsCapturing();
	const bool can_start_capture = GSConfig.EnableVideoCapture || GSConfig.EnableAudioCapture;

	if (BeginFullscreenWindow(window_pos, window_size, "pause_menu", ImVec4(0.0f, 0.0f, 0.0f, 0.0f), 0.0f,
			ImVec2(10.0f, 10.0f), ImGuiWindowFlags_NoBackground))
	{
		static constexpr u32 submenu_item_count[] = {
			8, // None
			4, // Exit
			3, // Achievements
			3, // Capture
			4, // Emulation
			3, // Settings
		};

		const bool just_focused = ResetFocusHere();
		BeginMenuButtons(submenu_item_count[static_cast<u32>(submenu)], 1.0f, ImGuiFullscreen::LAYOUT_MENU_BUTTON_X_PADDING,
			ImGuiFullscreen::LAYOUT_MENU_BUTTON_Y_PADDING, ImGuiFullscreen::LAYOUT_MENU_BUTTON_HEIGHT_NO_SUMMARY);

		switch (submenu)
		{
			case PauseSubMenu::None:
			{
				// NOTE: Menu close must come first, because otherwise VM destruction options will race.
				const bool can_load_state = s_current_disc_crc != 0 && !Achievements::IsHardcoreModeActive();
				const bool can_save_state = s_current_disc_crc != 0;

				if (just_focused)
					ImGui::SetFocusID(ImGui::GetID(FSUI_ICONSTR(ICON_FA_PLAY, "Resume Game")), ImGui::GetCurrentWindow());

				if (ActiveButton(FSUI_ICONSTR(ICON_FA_PLAY, "Resume Game"), false) || WantsToCloseMenu())
					ClosePauseMenu();

				if (ActiveButton(FSUI_ICONSTR(ICON_FA_ARROW_ROTATE_LEFT, "Load State"), false, can_load_state))
				{
					if (OpenSaveStateSelector(true))
						s_current_main_window = MainWindowType::None;
				}

				if (ActiveButton(FSUI_ICONSTR(ICON_FA_DOWNLOAD, "Save State"), false, can_save_state))
				{
					if (OpenSaveStateSelector(false))
						s_current_main_window = MainWindowType::None;
				}

				if (ActiveButtonWithRightText(FSUI_ICONSTR(ICON_FA_TROPHY, "Achievements"), Achievements::HasLeaderboards() ? ICON_FA_CHEVRON_RIGHT : nullptr,
						false, Achievements::HasAchievementsOrLeaderboards()))
				{
					// skip second menu and go straight to cheevos if there's no lbs
					if (!Achievements::HasLeaderboards())
						OpenAchievementsWindow();
					else
						OpenPauseSubMenu(PauseSubMenu::Achievements);
				}

				const IconStackString<256> capture_title(ICON_FA_PHOTO_FILM, FSUI_NSTR("Capture"));
				if (ActiveButtonWithRightText(capture_title.c_str(), ICON_FA_CHEVRON_RIGHT, false))
					OpenPauseSubMenu(PauseSubMenu::Capture);

				if (is_capturing && ImGui::IsItemVisible())
				{
					const ImRect text_bb(ImGui::GetItemRectMin() + ImGui::GetStyle().FramePadding,
						ImGui::GetItemRectMax() - ImGui::GetStyle().FramePadding);
					ImGui::PushFont(g_large_font.first, g_large_font.second);
					const float gap = LayoutScale(10.0f);
					const ImRect status_bb(
						ImVec2(text_bb.Min.x + ImGui::CalcTextSize(capture_title.c_str()).x + gap, text_bb.Min.y),
						ImVec2(text_bb.Max.x - ImGui::CalcTextSize(ICON_FA_CHEVRON_RIGHT).x - gap, text_bb.Max.y));
					const char* status = FSUI_CSTR("Recording");
					const float icon_width = ImGui::CalcTextSize(ICON_PF_CIRCLE).x;
					const float icon_gap = LayoutScale(6.0f);
					if (status_bb.GetWidth() >= icon_width)
					{
						const ImVec2 icon_pos(ImMax(status_bb.Min.x,
												  status_bb.Max.x - ImGui::CalcTextSize(status).x - icon_gap - icon_width),
							status_bb.Min.y);
						const ImRect icon_bb(icon_pos, ImVec2(icon_pos.x + icon_width, status_bb.Max.y));
						ImGui::PushStyleColor(ImGuiCol_Text, IM_COL32(255, 0, 0, 255));
						ImGuiFullscreen::RenderTextClippedWithShadow(icon_bb.Min, icon_bb.Max, ICON_PF_CIRCLE);
						ImGui::PopStyleColor();

						const ImRect label_bb(ImVec2(icon_bb.Max.x + icon_gap, status_bb.Min.y), status_bb.Max);
						if (label_bb.GetWidth() > 0.0f)
						{
							ImGui::PushStyleVar(ImGuiStyleVar_Alpha, ImGui::GetStyle().Alpha * 0.60f);
							ImGuiFullscreen::RenderTextClippedWithShadow(label_bb.Min, label_bb.Max, status,
								nullptr, nullptr, ImVec2(1.0f, 0.0f));
							ImGui::PopStyleVar();
						}
					}
					ImGui::PopFont();
				}

				if (ActiveButtonWithRightText(FSUI_ICONSTR(ICON_FA_MICROCHIP, "Emulation"), ICON_FA_CHEVRON_RIGHT, false))
					OpenPauseSubMenu(PauseSubMenu::Emulation);

				if (ActiveButtonWithRightText(FSUI_ICONSTR(ICON_FA_SLIDERS, "Settings"), ICON_FA_CHEVRON_RIGHT, false))
					OpenPauseSubMenu(PauseSubMenu::Settings);

				if (ActiveButtonWithRightText(FSUI_ICONSTR(ICON_FA_POWER_OFF, "Close Game"), can_save_state ? ICON_FA_CHEVRON_RIGHT : nullptr, false))
				{
					// skip submenu when we can't save anyway
					if (!can_save_state)
						RequestShutdown(false);
					else
						OpenPauseSubMenu(PauseSubMenu::Exit);
				}
			}
			break;

			case PauseSubMenu::Exit:
			{
				if (just_focused)
				{
					ImGui::SetFocusID(ImGui::GetID(FSUI_ICONSTR(ICON_FA_POWER_OFF, "Exit Without Saving")), ImGui::GetCurrentWindow());
				}

				if (ActiveButton(FSUI_ICONSTR(ICON_PF_BACKWARD, "Back To Pause Menu"), false) || WantsToCloseMenu())
				{
					OpenPauseSubMenu(PauseSubMenu::None);
					break;
				}

				if (ActiveButton(FSUI_ICONSTR(ICON_FA_ARROWS_SPIN, "Reset System"), false))
				{
					RequestReset();
				}

				if (ActiveButton(FSUI_ICONSTR(ICON_FA_FLOPPY_DISK, "Exit And Save State"), false))
					RequestShutdown(true);

				if (ActiveButton(FSUI_ICONSTR(ICON_FA_POWER_OFF, "Exit Without Saving"), false))
					RequestShutdown(false);
			}
			break;

			case PauseSubMenu::Achievements:
			{
				if (just_focused)
					ImGui::SetFocusID(ImGui::GetID(FSUI_ICONSTR(ICON_FA_TROPHY, "Achievements")), ImGui::GetCurrentWindow());

				if (ActiveButton(FSUI_ICONSTR(ICON_PF_BACKWARD, "Back To Pause Menu"), false) || WantsToCloseMenu())
				{
					OpenPauseSubMenu(PauseSubMenu::None);
					break;
				}

				if (ActiveButton(FSUI_ICONSTR(ICON_FA_TROPHY, "Achievements"), false))
					OpenAchievementsWindow();

				if (ActiveButton(FSUI_ICONSTR(ICON_FA_STOPWATCH, "Leaderboards"), false))
					OpenLeaderboardsWindow();
			}
			break;

			case PauseSubMenu::Capture:
			{
				if (just_focused)
					ImGui::SetFocusID(ImGui::GetID(FSUI_ICONSTR(ICON_FA_CAMERA, "Save Screenshot")), ImGui::GetCurrentWindow());

				if (ActiveButton(FSUI_ICONSTR(ICON_PF_BACKWARD, "Back To Pause Menu"), false) || WantsToCloseMenu())
				{
					OpenPauseSubMenu(PauseSubMenu::None);
					break;
				}

				if (ActiveButton(FSUI_ICONSTR(ICON_FA_CAMERA, "Save Screenshot"), false))
				{
					GSQueueSnapshot(std::string());
					ClosePauseMenu();
				}

				if (ActiveButton(is_capturing ? FSUI_ICONSTR(ICON_FA_VIDEO_SLASH, "Stop Recording") : FSUI_ICONSTR(ICON_FA_VIDEO, "Start Recording"),
						false, is_capturing || can_start_capture))
				{
					GSToggleVideoCapture();
					ClosePauseMenu();
				}
			}
			break;

			case PauseSubMenu::Emulation:
			{
				if (just_focused)
					ImGui::SetFocusID(ImGui::GetID(FSUI_ICONSTR(ICON_FA_FORWARD_FAST, "Toggle Frame Limit")), ImGui::GetCurrentWindow());

				if (ActiveButton(FSUI_ICONSTR(ICON_PF_BACKWARD, "Back To Pause Menu"), false) || WantsToCloseMenu())
				{
					OpenPauseSubMenu(PauseSubMenu::None);
					break;
				}

				if (ActiveButton(FSUI_ICONSTR(ICON_FA_FORWARD_FAST, "Toggle Frame Limit"), false))
				{
					ClosePauseMenu();
					DoToggleFrameLimit();
				}

				if (ActiveButton(GSIsHardwareRenderer() ? FSUI_ICONSTR(ICON_FA_PAINTBRUSH, "Switch To Software Renderer") :
														  FSUI_ICONSTR(ICON_FA_PAINTBRUSH, "Switch To Hardware Renderer"),
						false))
				{
					ClosePauseMenu();
					DoToggleSoftwareRenderer();
				}

				if (ActiveButton(FSUI_ICONSTR(ICON_FA_COMPACT_DISC, "Change Disc"), false))
				{
					s_current_main_window = MainWindowType::None;
					RequestChangeDisc();
				}
			}
			break;

			case PauseSubMenu::Settings:
			{
				const bool can_change_game_settings = s_current_disc_crc != 0;
				if (just_focused)
					ImGui::SetFocusID(ImGui::GetID(can_change_game_settings ? FSUI_ICONSTR(ICON_FA_WRENCH, "Game Properties") :
																			  FSUI_ICONSTR(ICON_FA_SLIDERS, "Global Settings")),
						ImGui::GetCurrentWindow());

				if (ActiveButton(FSUI_ICONSTR(ICON_PF_BACKWARD, "Back To Pause Menu"), false) || WantsToCloseMenu())
				{
					OpenPauseSubMenu(PauseSubMenu::None);
					break;
				}

				if (ActiveButton(FSUI_ICONSTR(ICON_FA_WRENCH, "Game Properties"), false, can_change_game_settings))
					SwitchToGameSettings();

				if (ActiveButton(FSUI_ICONSTR(ICON_FA_SLIDERS, "Global Settings"), false))
					SwitchToSettings();
			}
			break;
		}

		EndMenuButtons();

		if (!ImGui::IsPopupOpen(0u, ImGuiPopupFlags_AnyPopup))
			ImGui::NavMoveRequestTryWrapping(ImGui::GetCurrentWindow(), ImGuiNavMoveFlags_LoopY);

		// Draw achievements before ending the window so they stay below the header.
		if (Achievements::HasAchievementsOrLeaderboards())
			Achievements::DrawPauseMenuOverlays();

		EndFullscreenWindow();
	}

	const std::string_view back_text = (submenu == PauseSubMenu::None) ? FSUI_VSTR("Return To Game") : FSUI_VSTR("Back");
	if (IsGamepadInputSource())
	{
		const bool circleOK = ImGui::GetIO().ConfigNavSwapGamepadButtons;
		const auto glyphs = GetGamepadGlyphs();
		SetFullscreenFooterText(std::array{
			std::make_pair(glyphs.dpad_ud, FSUI_VSTR("Change Selection")),
			std::make_pair(glyphs.confirm(circleOK), FSUI_VSTR("Select")),
			std::make_pair(glyphs.cancel(circleOK), back_text),
		});
	}
	else
	{
		SetFullscreenFooterText(std::array{
			std::make_pair(ICON_PF_ARROW_UP ICON_PF_ARROW_DOWN, FSUI_VSTR("Change Selection")),
			std::make_pair(ICON_PF_ENTER, FSUI_VSTR("Select")),
			std::make_pair(ICON_PF_ESC, back_text),
		});
	}
}

void FullscreenUI::InitializePlaceholderSaveStateListEntry(SaveStateListEntry* li, s32 slot)
{
	li->title = fmt::format("{}##game_slot_{}", TinyString::from_format(FSUI_FSTR("Save Slot {0}"), slot), slot);
	li->summary = FSUI_STR("No save present in this slot.");
	li->path = {};
	li->timestamp = 0;
	li->slot = slot;
	li->preview_texture = {};
}

bool FullscreenUI::InitializeSaveStateListEntry(
	SaveStateListEntry* li, const std::string& title, const std::string& serial, u32 crc, s32 slot, bool backup)
{
	std::string filename(VMManager::GetSaveStateFileName(serial.c_str(), crc, slot, backup));
	FILESYSTEM_STAT_DATA sd;
	if (filename.empty() || !FileSystem::StatFile(filename.c_str(), &sd))
	{
		InitializePlaceholderSaveStateListEntry(li, slot);
		return false;
	}

	li->title = fmt::format("{}##game_slot_{}", TinyString::from_format(FSUI_FSTR("{0} Slot {1}"), backup ? "Backup Save" : "Save", slot), slot);
	li->summary = fmt::format(FSUI_FSTR("Saved {}"), TimeToPrintableString(sd.ModificationTime));
	li->slot = slot;
	li->timestamp = sd.ModificationTime;
	li->path = std::move(filename);

	li->preview_texture.reset();

	u32 screenshot_width, screenshot_height;
	std::vector<u32> screenshot_pixels;
	if (SaveState_ReadScreenshot(li->path, &screenshot_width, &screenshot_height, &screenshot_pixels))
	{
		li->preview_texture =
			std::unique_ptr<GSTexture>(g_gs_device->CreateTexture(screenshot_width, screenshot_height, 1, GSTexture::Format::Color));
		if (!li->preview_texture || !li->preview_texture->Update(GSVector4i(0, 0, screenshot_width, screenshot_height),
										screenshot_pixels.data(), sizeof(u32) * screenshot_width))
		{
			Console.Error("Failed to upload save state image to GPU");
			if (li->preview_texture)
				g_gs_device->Recycle(li->preview_texture.release());
		}
	}

	return true;
}

void FullscreenUI::ClearSaveStateEntryList()
{
	for (SaveStateListEntry& entry : s_save_state_selector_slots)
	{
		if (entry.preview_texture)
			s_cleanup_textures.push_back(std::move(entry.preview_texture));
	}
	s_save_state_selector_slots.clear();
}

u32 FullscreenUI::PopulateSaveStateListEntries(const std::string& title, const std::string& serial, u32 crc)
{
	ClearSaveStateEntryList();

	for (s32 i = 1; i <= VMManager::NUM_SAVE_STATE_SLOTS; i++)
	{
		SaveStateListEntry li;
		if (InitializeSaveStateListEntry(&li, title, serial, crc, i) || !s_save_state_selector_loading)
			s_save_state_selector_slots.push_back(std::move(li));

		if (s_save_state_selector_loading)
		{
			SaveStateListEntry bli;
			if (InitializeSaveStateListEntry(&bli, title, serial, crc, i, true))
				s_save_state_selector_slots.push_back(std::move(bli));
		}
	}

	return static_cast<u32>(s_save_state_selector_slots.size());
}

bool FullscreenUI::OpenLoadStateSelectorForGame(const std::string& game_path)
{
	auto lock = GameList::GetLock();
	const GameList::Entry* entry = GameList::GetEntryForPath(game_path.c_str());
	if (entry)
	{
		s_save_state_selector_loading = true;
		if (PopulateSaveStateListEntries(entry->title.c_str(), entry->serial.c_str(), entry->crc) > 0)
		{
			s_save_state_selector_open = true;
			s_save_state_selector_resuming = false;
			s_save_state_selector_game_path = game_path;
			return true;
		}
	}

	ShowToast(ICON_FA_FLOPPY_DISK, FSUI_STR("No save states found."), 5.0f);
	return false;
}

bool FullscreenUI::OpenSaveStateSelector(bool is_loading)
{
	s_save_state_selector_game_path = {};
	s_save_state_selector_loading = is_loading;
	s_save_state_selector_resuming = false;
	if (PopulateSaveStateListEntries(s_current_game_title.c_str(), s_current_disc_serial.c_str(), s_current_disc_crc) > 0)
	{
		s_save_state_selector_open = true;
		return true;
	}

	ShowToast(ICON_FA_FLOPPY_DISK, FSUI_STR("No save states found."), 5.0f);
	return false;
}

void FullscreenUI::CloseSaveStateSelector()
{
	ClearSaveStateEntryList();
	s_save_state_selector_open = false;
	s_save_state_selector_submenu_index = -1;
	s_save_state_selector_loading = false;
	s_save_state_selector_resuming = false;
	s_save_state_selector_game_path = {};
}

void FullscreenUI::DrawSaveStateSelector(bool is_loading)
{
	ImGuiIO& io = ImGui::GetIO();
	const float title_line_height = GetLineHeight(g_large_font);
	const float summary_line_height = GetLineHeight(g_medium_font);

	ImGui::SetNextWindowPos(ImVec2(0.0f, 0.0f));
	ImGui::SetNextWindowSize(io.DisplaySize - LayoutScale(0.0f, LAYOUT_FOOTER_HEIGHT));

	ImGui::PushStyleVar(ImGuiStyleVar_WindowPadding, ImVec2(0.0f, 0.0f));
	ImGui::PushStyleVar(ImGuiStyleVar_WindowBorderSize, 0.0f);
	ImGui::PushStyleVar(ImGuiStyleVar_WindowRounding, 0.0f);
	ImGui::PushStyleVar(ImGuiStyleVar_ChildRounding, 0.0f);
	ImGui::PushStyleVar(ImGuiStyleVar_ChildBorderSize, 0.0f);

	const char* window_title = is_loading ? FSUI_CSTR("Load State") : FSUI_CSTR("Save State");
	ImGui::OpenPopup(window_title);

	bool is_open = true;
	const bool valid = ImGui::BeginPopupModal(window_title, &is_open,
		ImGuiWindowFlags_NoCollapse | ImGuiWindowFlags_NoResize | ImGuiWindowFlags_NoMove | ImGuiWindowFlags_NoTitleBar |
			ImGuiWindowFlags_NoBackground);
	if (!valid || !is_open)
	{
		if (valid)
			ImGui::EndPopup();

		ImGui::PopStyleVar(5);
		if (!is_open)
		{
			CloseSaveStateSelector();
			ReturnToPreviousWindow();
		}
		return;
	}

	const ImVec2 heading_size =
		ImVec2(io.DisplaySize.x, title_line_height +
									 (LayoutScale(LAYOUT_MENU_BUTTON_Y_PADDING) * 2.0f) + LayoutScale(2.0f));

	ImGui::PushStyleColor(ImGuiCol_ChildBg, ModAlpha(UIPrimaryColor, 0.9f));

	if (ImGui::BeginChild("state_titlebar", heading_size, ImGuiChildFlags_NavFlattened, 0))
	{
		BeginNavBar();
		if (NavButton(ICON_PF_BACKWARD, true, true))
		{
			CloseSaveStateSelector();
			ReturnToPreviousWindow();
		}

		NavTitle(is_loading ? FSUI_CSTR("Load State") : FSUI_CSTR("Save State"));
		EndNavBar();
		ImGui::EndChild();
	}

	ImGui::PopStyleColor();
	ImGui::PushStyleColor(ImGuiCol_ChildBg, ModAlpha(UIBackgroundColor, VMManager::HasValidVM() ? 0.0f : 0.9f));
	ImGui::SetCursorPos(ImVec2(0.0f, heading_size.y));

	bool close_handled = false;
	if (s_save_state_selector_open &&
		ImGui::BeginChild("state_list", ImVec2(io.DisplaySize.x, io.DisplaySize.y - LayoutScale(LAYOUT_FOOTER_HEIGHT) - heading_size.y),
			ImGuiChildFlags_NavFlattened, 0))
	{
		BeginMenuButtons();

		const ImGuiStyle& style = ImGui::GetStyle();

		const float title_spacing = LayoutScale(10.0f);
		const float summary_spacing = LayoutScale(4.0f);
		const float item_spacing = LayoutScale(20.0f);
		const float item_width_with_spacing = std::floor(LayoutScale(LAYOUT_SCREEN_WIDTH / 4.0f));
		const float item_width = item_width_with_spacing - item_spacing;
		const float image_width = item_width - (style.FramePadding.x * 2.0f);
		const float image_height = image_width / 1.33f;
		const ImVec2 image_size(image_width, image_height);
		const float item_height = (style.FramePadding.y * 2.0f) + image_height + title_spacing + title_line_height + summary_spacing +
		                          summary_line_height;
		const ImVec2 item_size(item_width, item_height);
		const u32 grid_count_x = std::floor(ImGui::GetWindowWidth() / item_width_with_spacing);
		const float start_x =
			(static_cast<float>(ImGui::GetWindowWidth()) - (item_width_with_spacing * static_cast<float>(grid_count_x))) * 0.5f;

		u32 grid_x = 0;
		for (u32 i = 0; i < s_save_state_selector_slots.size();)
		{
			if (i == 0)
				ResetFocusHere();

			if (static_cast<s32>(i) == s_save_state_selector_submenu_index)
			{
				SaveStateListEntry& entry = s_save_state_selector_slots[i];

				// can't use a choice dialog here, because we're already in a modal...
				ImGuiFullscreen::PushResetLayout();
				ImGui::PushFont(g_large_font.first, g_large_font.second);
				ImGui::PushStyleVar(ImGuiStyleVar_WindowRounding, LayoutScale(10.0f));
				ImGui::PushStyleVar(ImGuiStyleVar_FramePadding, LayoutScale(LAYOUT_MENU_BUTTON_X_PADDING, LAYOUT_MENU_BUTTON_Y_PADDING));
				ImGui::PushStyleVar(ImGuiStyleVar_FrameBorderSize, 0.0f);
				ImGui::PushStyleColor(ImGuiCol_Text, UIPrimaryTextColor);
				ImGui::PushStyleColor(ImGuiCol_TitleBg, UIPrimaryDarkColor);
				ImGui::PushStyleColor(ImGuiCol_TitleBgActive, UIPrimaryColor);
				ImGui::PushStyleColor(ImGuiCol_PopupBg, UIPopupBackgroundColor);

				const float width = LayoutScale(600.0f);
				const float title_height =
					ImGui::GetFrameHeight() + ImGui::GetStyle().WindowPadding.y * 2.0f;
				// Use the same rounding and padding as the menu buttons.
				const float button_height = LayoutScale(ImGuiFullscreen::LayoutUnscale(title_line_height)) +
				                            LayoutScale(LAYOUT_MENU_BUTTON_Y_PADDING) * 2.0f;
				const float height = title_height + button_height * 3.0f;
				ImGui::SetNextWindowSize(ImVec2(width, height));
				ImGui::SetNextWindowPos(ImGui::GetIO().DisplaySize * 0.5f, ImGuiCond_Always, ImVec2(0.5f, 0.5f));
				ImGui::OpenPopup(entry.title.c_str());

				// don't let the back button flow through to the main window
				bool submenu_open = !WantsToCloseMenu();
				close_handled ^= submenu_open;

				bool closed = false;
				if (ImGui::BeginPopupModal(
						entry.title.c_str(), &is_open, ImGuiWindowFlags_NoCollapse | ImGuiWindowFlags_NoResize | ImGuiWindowFlags_NoMove))
				{
					ImGui::PushStyleColor(ImGuiCol_Text, UIBackgroundTextColor);

					BeginMenuButtons();

					if (ActiveButton(
							is_loading ? FSUI_ICONSTR(ICON_FA_FOLDER_OPEN, "Load State") : FSUI_ICONSTR(ICON_FA_FOLDER_OPEN, "Save State"),
							false, is_loading ? !Achievements::IsHardcoreModeActive() : true, LAYOUT_MENU_BUTTON_HEIGHT_NO_SUMMARY))
					{
						if (is_loading)
							DoLoadState(std::move(entry.path), entry.slot, false);
						else
							DoSaveState(entry.slot);

						CloseSaveStateSelector();
						ReturnToMainWindow();
						closed = true;
					}

					if (ActiveButton(FSUI_ICONSTR(ICON_FA_TRASH, "Delete Save"), false, true, LAYOUT_MENU_BUTTON_HEIGHT_NO_SUMMARY))
					{
						if (!FileSystem::FileExists(entry.path.c_str()))
						{
							ShowToast(ICON_FA_TRIANGLE_EXCLAMATION, fmt::format(FSUI_FSTR("{} does not exist."), ImGuiFullscreen::RemoveHash(entry.title)));
							is_open = true;
						}
						else if (FileSystem::DeleteFilePath(entry.path.c_str()))
						{
							ShowToast(ICON_FA_TRASH, fmt::format(FSUI_FSTR("{} deleted."), ImGuiFullscreen::RemoveHash(entry.title)));
							if (s_save_state_selector_loading)
								s_save_state_selector_slots.erase(s_save_state_selector_slots.begin() + i);
							else
								InitializePlaceholderSaveStateListEntry(&entry, entry.slot);

							// Close if this was the last state.
							if (s_save_state_selector_slots.empty())
							{
								CloseSaveStateSelector();
								ReturnToMainWindow();
								closed = true;
							}
							else
							{
								is_open = false;
							}
						}
						else
						{
							ShowToast(ICON_FA_TRIANGLE_EXCLAMATION, fmt::format(FSUI_FSTR("Failed to delete {}."), ImGuiFullscreen::RemoveHash(entry.title)));
							is_open = false;
						}
					}

					if (ActiveButton(FSUI_ICONSTR(ICON_FA_SQUARE_XMARK, "Close Menu"), false, true, LAYOUT_MENU_BUTTON_HEIGHT_NO_SUMMARY))
					{
						is_open = false;
					}

					EndMenuButtons();

					ImGui::PopStyleColor();
					ImGui::EndPopup();
				}
				if (!is_open)
				{
					s_save_state_selector_submenu_index = -1;
					if (!closed)
						QueueResetFocus(FocusResetType::WindowChanged);
				}

				ImGui::PopStyleColor(4);
				ImGui::PopStyleVar(3);
				ImGui::PopFont();
				ImGuiFullscreen::PopResetLayout();

				if (closed || i >= s_save_state_selector_slots.size())
					break;
			}

			ImGuiWindow* window = ImGui::GetCurrentWindow();
			if (window->SkipItems)
			{
				i++;
				continue;
			}

			if (grid_x == grid_count_x)
			{
				grid_x = 0;
				ImGui::SetCursorPosX(start_x);
				ImGui::SetCursorPosY(ImGui::GetCursorPosY() + item_spacing);
			}
			else
			{
				ImGui::SameLine(start_x + static_cast<float>(grid_x) * (item_width + item_spacing));
			}

			const SaveStateListEntry& entry = s_save_state_selector_slots[i];
			const ImGuiID id = window->GetID(static_cast<int>(i));
			const ImVec2 pos(window->DC.CursorPos);
			ImRect bb(pos, pos + item_size);
			ImGui::ItemSize(item_size);
			if (ImGui::ItemAdd(bb, id))
			{
				bool held;
				bool hovered;
				bool pressed = ImGui::ButtonBehavior(bb, id, &hovered, &held, 0);
				if (hovered)
				{
					const ImU32 col = ImGui::GetColorU32(held ? ImGuiCol_ButtonActive : ImGuiCol_ButtonHovered, 0.7f);

					const float t = std::min<float>(std::abs(std::sin(ImGui::GetTime() * 0.75) * 1.1), 1.0f);
					ImGui::PushStyleColor(ImGuiCol_Border, ImGui::GetColorU32(ImGuiCol_Border, t));

					ImGuiFullscreen::DrawMenuButtonFrame(bb.Min, bb.Max, col, true, 0.0f);

					ImGui::PopStyleColor();
				}

				bb.Min += style.FramePadding;
				bb.Max -= style.FramePadding;

				const GSTexture* const screenshot = entry.preview_texture ? entry.preview_texture.get() : GetPlaceholderTexture().get();
				const ImRect image_rect(CenterImage(ImRect(bb.Min, bb.Min + image_size),
					ImVec2(static_cast<float>(screenshot->GetWidth()), static_cast<float>(screenshot->GetHeight()))));

				ImGui::GetWindowDrawList()->AddImage(reinterpret_cast<ImTextureID>(screenshot->GetNativeHandle()),
					image_rect.Min, image_rect.Max, ImVec2(0.0f, 0.0f), ImVec2(1.0f, 1.0f),
					entry.preview_texture ? IM_COL32_WHITE : ImGui::GetColorU32(UIBackgroundTextColor));

				const ImVec2 title_pos(bb.Min.x, bb.Min.y + image_height + title_spacing);
				const ImRect title_bb(title_pos, ImVec2(bb.Max.x, title_pos.y + title_line_height));
				ImGui::PushFont(g_large_font.first, g_large_font.second);
				ImGuiFullscreen::RenderTextClippedWithShadow(
					title_bb.Min, title_bb.Max, entry.title.c_str(), nullptr, nullptr, ImVec2(0.0f, 0.0f), &title_bb);
				ImGui::PopFont();

				if (!entry.summary.empty())
				{
					const ImVec2 summary_pos(bb.Min.x, title_bb.Max.y + summary_spacing);
					const ImRect summary_bb(summary_pos, ImVec2(bb.Max.x, summary_pos.y + summary_line_height));
					ImGui::PushFont(g_medium_font.first, g_medium_font.second);
					ImGuiFullscreen::RenderTextClippedWithShadow(
						summary_bb.Min, summary_bb.Max, entry.summary.c_str(), nullptr, nullptr, ImVec2(0.0f, 0.0f), &summary_bb);
					ImGui::PopFont();
				}

				if (pressed)
				{
					if (is_loading)
						DoLoadState(entry.path, entry.slot, false);
					else
						DoSaveState(entry.slot);

					CloseSaveStateSelector();
					ReturnToMainWindow();
					break;
				}
				else if (hovered && (ImGui::IsItemClicked(ImGuiMouseButton_Right) || ImGui::Shortcut(ImGuiKey_NavGamepadMenu) ||
										ImGui::Shortcut(ImGuiKey_F1)))
				{
					s_save_state_selector_submenu_index = static_cast<s32>(i);
				}
			}

			grid_x++;
			i++;
		}

		EndMenuButtons();
		ImGui::EndChild();
	}

	ImGui::PopStyleColor();

	ImGui::EndPopup();
	ImGui::PopStyleVar(5);

	if (!close_handled && WantsToCloseMenu())
	{
		CloseSaveStateSelector();
		ReturnToPreviousWindow();
	}
	else
	{
		if (IsGamepadInputSource())
		{
			const bool circleOK = ImGui::GetIO().ConfigNavSwapGamepadButtons;
			const bool swapNorthWest = ImGuiManager::IsGamepadNorthWestSwapped();
			const auto glyphs = GetGamepadGlyphs();
			SetFullscreenFooterText(std::array{
				std::make_pair(glyphs.dpad, FSUI_VSTR("Select State")),
				std::make_pair(swapNorthWest ? glyphs.north : glyphs.west, FSUI_VSTR("Options")),
				std::make_pair(glyphs.confirm(circleOK), FSUI_VSTR("Load/Save State")),
				std::make_pair(glyphs.cancel(circleOK), FSUI_VSTR("Cancel")),
			});
		}
		else
		{
			SetFullscreenFooterText(std::array{
				std::make_pair(ICON_PF_ARROW_UP ICON_PF_ARROW_DOWN ICON_PF_ARROW_LEFT ICON_PF_ARROW_RIGHT, FSUI_VSTR("Select State")),
				std::make_pair(ICON_PF_F1, FSUI_VSTR("Options")),
				std::make_pair(ICON_PF_ENTER, FSUI_VSTR("Load/Save State")),
				std::make_pair(ICON_PF_ESC, FSUI_VSTR("Cancel")),
			});
		}
	}
}

bool FullscreenUI::OpenLoadStateSelectorForGameResume(const GameList::Entry* entry)
{
	SaveStateListEntry slentry;
	if (!InitializeSaveStateListEntry(&slentry, entry->title, entry->serial, entry->crc, -1))
		return false;

	CloseSaveStateSelector();
	s_save_state_selector_slots.push_back(std::move(slentry));
	s_save_state_selector_game_path = entry->path;
	s_save_state_selector_loading = true;
	s_save_state_selector_open = true;
	s_save_state_selector_resuming = true;
	return true;
}

void FullscreenUI::DrawResumeStateSelector()
{
	ImGui::SetNextWindowSize(LayoutScale(800.0f, 600.0f));
	ImGui::SetNextWindowPos(ImGui::GetIO().DisplaySize * 0.5f, ImGuiCond_Always, ImVec2(0.5f, 0.5f));
	ImGui::OpenPopup(FSUI_CSTR("Load Resume State"));

	ImGui::PushFont(g_large_font.first, g_large_font.second);
	ImGui::PushStyleVar(ImGuiStyleVar_WindowRounding, LayoutScale(10.0f));
	ImGui::PushStyleVar(ImGuiStyleVar_WindowPadding, LayoutScale(20.0f, 20.0f));

	bool is_open = true;
	if (ImGui::BeginPopupModal(FSUI_CSTR("Load Resume State"), &is_open, ImGuiWindowFlags_NoTitleBar | ImGuiWindowFlags_NoResize | ImGuiWindowFlags_NoScrollbar))
	{
		const SaveStateListEntry& entry = s_save_state_selector_slots.front();
		ImGui::TextWrapped(FSUI_CSTR("A resume save state created at %s was found.\n\nDo you want to load this save and continue?"),
			TimeToPrintableString(entry.timestamp).c_str());

		const GSTexture* image = entry.preview_texture ? entry.preview_texture.get() : GetPlaceholderTexture().get();
		const float image_height = LayoutScale(250.0f);
		const float image_width = image_height * (static_cast<float>(image->GetWidth()) / static_cast<float>(image->GetHeight()));
		const ImVec2 pos(ImGui::GetCursorScreenPos() +
						 ImVec2((ImGui::GetCurrentWindow()->WorkRect.GetWidth() - image_width) * 0.5f, LayoutScale(20.0f)));
		const ImRect image_bb(pos, pos + ImVec2(image_width, image_height));
		ImGui::GetWindowDrawList()->AddImage(reinterpret_cast<ImTextureID>(image->GetNativeHandle()), image_bb.Min, image_bb.Max,
			ImVec2(0.0f, 0.0f), ImVec2(1.0f, 1.0f), entry.preview_texture ? IM_COL32_WHITE : ImGui::GetColorU32(UIBackgroundTextColor));

		ImGui::SetCursorPosY(ImGui::GetCursorPosY() + image_height + LayoutScale(40.0f));

		BeginMenuButtons();

		if (ActiveButton(FSUI_ICONSTR(ICON_FA_PLAY, "Load State"), false))
		{
			DoStartPath(s_save_state_selector_game_path, -1);
			is_open = false;
		}

		if (ActiveButton(FSUI_ICONSTR(ICON_FA_COMPACT_DISC, "Default Boot"), false))
		{
			DoStartPath(s_save_state_selector_game_path);
			is_open = false;
		}

		if (ActiveButton(FSUI_ICONSTR(ICON_FA_TRASH, "Delete State"), false))
		{
			if (FileSystem::DeleteFilePath(entry.path.c_str()))
			{
				DoStartPath(s_save_state_selector_game_path);
				is_open = false;
			}
			else
			{
				ShowToast(ICON_FA_TRIANGLE_EXCLAMATION, FSUI_STR("Failed to delete save state."));
			}
		}

		if (ActiveButton(FSUI_ICONSTR(ICON_FA_SQUARE_XMARK, "Cancel"), false) || WantsToCloseMenu())
		{
			ImGui::CloseCurrentPopup();
			is_open = false;
		}
		EndMenuButtons();

		ImGui::EndPopup();
	}

	ImGui::PopStyleVar(2);
	ImGui::PopFont();

	if (!is_open)
	{
		ClearSaveStateEntryList();
		s_save_state_selector_open = false;
		s_save_state_selector_loading = false;
		s_save_state_selector_resuming = false;
		s_save_state_selector_game_path = {};
	}
	else
	{
		SetStandardSelectionFooterText(false);
	}
}

void FullscreenUI::DoLoadState(std::string path, std::optional<s32> slot, bool backup)
{
	std::string boot_path = s_save_state_selector_game_path;
	Host::RunOnCPUThread([boot_path = std::move(boot_path), path = std::move(path), slot, backup]() {
		if (VMManager::HasValidVM())
		{
			Error error;
			if (!VMManager::LoadState(path.c_str(), &error))
			{
				ReportStateLoadError(error.GetDescription(), slot, backup);
				return;
			}

			if (!boot_path.empty() && VMManager::GetDiscPath() != boot_path)
				VMManager::ChangeDisc(CDVD_SourceType::Iso, std::move(boot_path));
		}
		else
		{
			VMBootParameters params;
			params.filename = std::move(boot_path);
			params.save_state = std::move(path);
			DoVMInitialize(params, false);
		}
	});
}

void FullscreenUI::DoSaveState(s32 slot)
{
	Host::RunOnCPUThread([slot]() {
		VMManager::SaveStateToSlot(slot, true, [slot](const std::string& error) {
			ReportStateSaveError(error, slot);
		});
	});
}

void FullscreenUI::PopulateGameListEntryList()
{
	const int sort = Host::GetBaseIntSettingValue("UI", "FullscreenUIGameSort", 0);
	const bool reverse = Host::GetBaseBoolSettingValue("UI", "FullscreenUIGameSortReverse", false);
	const bool favorites_only = Host::GetBaseBoolSettingValue("UI", "FullscreenUIFavoritesOnly", false);
	static int s_last_sort = -1;
	static bool s_last_reverse = false;
	static bool s_last_prefer_eng = false;
	static bool s_last_favorites_only = false;

	// Sort can be expensive, try to avoid when possible
	const u32 count = GameList::GetEntryCount();
	bool needs_update = s_game_list_needs_sort || sort != s_last_sort || reverse != s_last_reverse ||
	                    s_last_prefer_eng != s_prefer_english_titles || favorites_only != s_last_favorites_only;
	needs_update |= count != s_last_unsorted_entries.size();
	if (!needs_update)
	{
		for (u32 i = 0; i < count; i++)
		{
			if (GameList::GetEntryByIndex(i) != s_last_unsorted_entries[i])
			{
				needs_update = true;
				break;
			}
		}
	}

	if (!needs_update)
		return;
	s_game_list_needs_sort = false;

	s_last_sort = sort;
	s_last_reverse = reverse;
	s_last_prefer_eng = s_prefer_english_titles;
	s_last_favorites_only = favorites_only;

	s_game_list_sorted_entries.resize(count);
	s_last_unsorted_entries.resize(count);
	for (u32 i = 0; i < count; i++)
	{
		s_game_list_sorted_entries[i] = GameList::GetEntryByIndex(i);
		s_last_unsorted_entries[i] = s_game_list_sorted_entries[i];
	}
	if (favorites_only)
	{
		s_game_list_sorted_entries.erase(
			std::remove_if(s_game_list_sorted_entries.begin(), s_game_list_sorted_entries.end(),
				[](const GameList::Entry* entry) { return !entry->is_favorite; }),
			s_game_list_sorted_entries.end());
	}

	std::sort(s_game_list_sorted_entries.begin(), s_game_list_sorted_entries.end(),
		[sort, reverse](const GameList::Entry* lhs, const GameList::Entry* rhs) {
			if (lhs->is_favorite != rhs->is_favorite)
				return lhs->is_favorite;

			switch (sort)
			{
				case 0: // Type
				{
					if (lhs->type != rhs->type)
						return reverse ? (lhs->type > rhs->type) : (lhs->type < rhs->type);
				}
				break;

				case 1: // Serial
				{
					if (lhs->serial != rhs->serial)
						return reverse ? (lhs->serial > rhs->serial) : (lhs->serial < rhs->serial);
				}
				break;

				case 2: // Title
					break;

				case 3: // File Title
				{
					const std::string_view lhs_title(Path::GetFileTitle(lhs->path));
					const std::string_view rhs_title(Path::GetFileTitle(rhs->path));
					const int res =
						StringUtil::Strncasecmp(lhs_title.data(), rhs_title.data(), std::min(lhs_title.size(), rhs_title.size()));
					if (res != 0)
						return reverse ? (res > 0) : (res < 0);
				}
				break;

				case 4: // CRC
				{
					if (lhs->crc != rhs->crc)
						return reverse ? (lhs->crc > rhs->crc) : (lhs->crc < rhs->crc);
				}
				break;

				case 5: // Time Played
				{
					if (lhs->total_played_time != rhs->total_played_time)
					{
						return reverse ? (lhs->total_played_time > rhs->total_played_time) :
										 (lhs->total_played_time < rhs->total_played_time);
					}
				}
				break;

				case 6: // Last Played (reversed by default)
				{
					if (lhs->last_played_time != rhs->last_played_time)
					{
						return reverse ? (lhs->last_played_time < rhs->last_played_time) : (lhs->last_played_time > rhs->last_played_time);
					}
				}
				break;

				case 7: // Size
				{
					if (lhs->total_size != rhs->total_size)
					{
						return reverse ? (lhs->total_size > rhs->total_size) : (lhs->total_size < rhs->total_size);
					}
				}
				break;
			}

			// fallback to title when all else is equal
			const int res = Host::LocaleSensitiveCompare(lhs->GetTitleSort(s_prefer_english_titles), rhs->GetTitleSort(s_prefer_english_titles));
			return reverse ? (res > 0) : (res < 0);
		});
}

void FullscreenUI::DrawGameListWindow()
{
	auto game_list_lock = GameList::GetLock();
	AppearanceSettingsChanged();
	PopulateGameListEntryList();

	if (ImGui::IsKeyPressed(ImGuiKey_NavGamepadContextMenu, false) || ImGui::IsKeyPressed(ImGuiKey_F1, false))
	{
		s_game_list_view = static_cast<GameListView>((static_cast<u32>(s_game_list_view) + 1) % static_cast<u32>(GameListView::Count));
	}
	else if (ImGui::IsKeyPressed(ImGuiKey_GamepadStart, false) || ImGui::IsKeyPressed(ImGuiKey_F2))
	{
		s_current_main_window = MainWindowType::GameListSettings;
		QueueResetFocus(FocusResetType::WindowChanged);
	}
	else if (ImGui::IsKeyPressed(ImGuiKey_GamepadBack, false) || ImGui::IsKeyPressed(ImGuiKey_F4, false))
	{
		OpenCoverDownloaderWindow();
	}
	else if (ImGui::IsKeyPressed(ImGuiKey_GamepadL2, false) || ImGui::IsKeyPressed(ImGuiKey_F5, false))
	{
		ShowToast(std::string(), FSUI_STR("Scanning for new games..."), 4.0f);
		Host::RefreshGameListAsync(false);
	}

	if (s_game_list_view == GameListView::PS5Home)
	{
		DrawPS5Home();
	}
	else
	{
		ImGuiIO& io = ImGui::GetIO();
		const ImVec2 heading_size =
			ImVec2(io.DisplaySize.x, GetLineHeight(g_large_font) +
										 (LayoutScale(LAYOUT_MENU_BUTTON_Y_PADDING) * 2.0f) + LayoutScale(2.0f));

		const float bg_alpha = VMManager::HasValidVM() ? 0.90f : 1.0f;

		if (BeginFullscreenWindow(ImVec2(0.0f, 0.0f), heading_size, "gamelist_view", MulAlpha(UIPrimaryColor, bg_alpha)))
		{
			static constexpr float ITEM_WIDTH = 25.0f;
			static constexpr const char* icons[] = {ICON_FA_GAMEPAD, ICON_FA_BORDER_ALL, ICON_FA_LIST};
			static constexpr const char* titles[] = {FSUI_NSTR("PS5 Home"), FSUI_NSTR("Game Grid"), FSUI_NSTR("Game List")};
			static constexpr u32 count = std::size(titles);

			BeginNavBar();

			if (NavButton(ICON_PF_BACKWARD, true, true))
				SwitchToLanding();

			NavTitle(Host::TranslateToCString(TR_CONTEXT, titles[static_cast<u32>(s_game_list_view)]));
			RightAlignNavButtons(count, ITEM_WIDTH, LAYOUT_MENU_BUTTON_HEIGHT_NO_SUMMARY);

			for (u32 i = 0; i < count; i++)
			{
				if (NavButton(icons[i], static_cast<GameListView>(i) == s_game_list_view, true, ITEM_WIDTH,
						LAYOUT_MENU_BUTTON_HEIGHT_NO_SUMMARY))
				{
					s_game_list_view = static_cast<GameListView>(i);
				}
			}

			EndNavBar();
		}

		EndFullscreenWindow();

		switch (s_game_list_view)
		{
			case GameListView::Grid:
				DrawGameGrid(heading_size);
				break;
			case GameListView::List:
				DrawGameList(heading_size);
				break;
			default:
				break;
		}
	}

	if (VMManager::GetState() != VMState::Shutdown)
	{
		// Dummy window to prevent interacting with the game list while loading.
		ImGui::PushStyleColor(ImGuiCol_WindowBg, ImVec4(1.0f, 1.0f, 1.0f, 1.0f));
		ImGui::SetNextWindowSize(ImGui::GetIO().DisplaySize);
		ImGui::SetNextWindowPos(ImVec2(0, 0));
		ImGui::SetNextWindowBgAlpha(0.25f);
		ImGui::Begin("##dummy", nullptr, ImGuiWindowFlags_NoDecoration);
		ImGui::End();
		ImGui::PopStyleColor();
	}

	if (IsGamepadInputSource())
	{
		const bool circleOK = ImGui::GetIO().ConfigNavSwapGamepadButtons;
		const bool swapNorthWest = ImGuiManager::IsGamepadNorthWestSwapped();
		const auto glyphs = GetGamepadGlyphs();
		SetFullscreenFooterText(std::array{
			std::make_pair(glyphs.dpad, FSUI_VSTR("Select Game")),
			std::make_pair(glyphs.select, FSUI_VSTR("Cover Downloader")),
			std::make_pair(glyphs.start, FSUI_VSTR("Settings")),
			std::make_pair(ICON_PF_LEFT_TRIGGER_L2, FSUI_VSTR("Refresh List")),
			std::make_pair(swapNorthWest ? glyphs.west : glyphs.north, FSUI_VSTR("Change View")),
			std::make_pair(swapNorthWest ? glyphs.north : glyphs.west, FSUI_VSTR("Launch Options")),
			std::make_pair(glyphs.confirm(circleOK), FSUI_VSTR("Start Game")),
			std::make_pair(glyphs.cancel(circleOK), FSUI_VSTR("Back")),
		});
	}
	else
	{
		SetFullscreenFooterText(std::array{
			std::make_pair(ICON_PF_ARROW_UP ICON_PF_ARROW_DOWN ICON_PF_ARROW_LEFT ICON_PF_ARROW_RIGHT, FSUI_VSTR("Select Game")),
			std::make_pair(ICON_PF_F1, FSUI_VSTR("Change View")),
			std::make_pair(ICON_PF_F2, FSUI_VSTR("Settings")),
			std::make_pair(ICON_PF_F3, FSUI_VSTR("Launch Options")),
			std::make_pair(ICON_PF_F4, FSUI_VSTR("Cover Downloader")),
			std::make_pair(ICON_PF_F5, FSUI_VSTR("Refresh List")),
			std::make_pair(ICON_PF_ENTER, FSUI_VSTR("Start Game")),
			std::make_pair(ICON_PF_ESC, FSUI_VSTR("Back")),
		});
	}
}

std::string_view FullscreenUI::TrimString(const std::pair<ImFont*, float>& font, std::string_view str, float available_space)
{
	const char* beg = str.data();
	const char* end = beg + str.size();
	float full_width = font.first->CalcTextSizeA(font.second, INFINITY, 0, beg, end).x;
	if (full_width <= available_space)
		return str;
	float ellipsis_width = font.first->CalcTextSizeA(font.second, INFINITY, 0.0f, g_ellipsis).x;
	const char* trimmed = end;
	font.first->CalcTextSizeA(font.second, available_space - ellipsis_width, 0, beg, end, &trimmed);
	return std::string_view(beg, trimmed);
}

void FullscreenUI::DrawGameList(const ImVec2& heading_size)
{
	ImGui::PushStyleColor(ImGuiCol_WindowBg, UIBackgroundColor);

	if (!BeginFullscreenColumns(nullptr, heading_size.y, true, true))
	{
		EndFullscreenColumns();
		ImGui::PopStyleColor();
		return;
	}

	if (!AreAnyDialogsOpen() && WantsToCloseMenu())
		SwitchToLanding();

	const GameList::Entry* selected_entry = nullptr;

	if (BeginFullscreenColumnWindow(0.0f, -530.0f, "game_list_entries"))
	{
		const float title_height = GetLineHeight(g_large_font);
		const float spacing = LayoutScale(4.0f);
		const ImVec2 image_size(LayoutScale(LAYOUT_MENU_BUTTON_HEIGHT * 0.68f, LAYOUT_MENU_BUTTON_HEIGHT));
		const float item_height = std::max(LAYOUT_MENU_BUTTON_HEIGHT,
			ImGuiFullscreen::LayoutUnscale(title_height + spacing + GetLineHeight(g_medium_font)));

		ResetFocusHere();

		BeginMenuButtons();

		// TODO: replace with something not heap allocating
		std::string summary;

		for (const GameList::Entry* entry : s_game_list_sorted_entries)
		{
			ImRect bb;
			bool visible, hovered;
			bool pressed = MenuButtonFrame(entry->path.c_str(), true, item_height, &visible, &hovered, &bb.Min, &bb.Max);
			if (!visible)
				continue;

			summary.clear();
			if (entry->serial.empty())
				fmt::format_to(std::back_inserter(summary), "{} - ", GameList::RegionToString(entry->region, true));
			else
				fmt::format_to(std::back_inserter(summary), "{} - {} - ", entry->serial, GameList::RegionToString(entry->region, true));

			const std::string_view filename(Path::GetFileName(entry->path));
			summary.append(filename);

			DrawGameCover(entry, ImGui::GetWindowDrawList(), bb.Min, bb.Min + image_size);

			const float midpoint = bb.Min.y + title_height + spacing;
			const float text_start_x = bb.Min.x + image_size.x + LayoutScale(15.0f);
			const ImRect title_bb(ImVec2(text_start_x, bb.Min.y), ImVec2(bb.Max.x, midpoint));
			const ImRect summary_bb(ImVec2(text_start_x, midpoint), bb.Max);
			const std::string& title = entry->GetTitle(s_prefer_english_titles);

			ImGui::PushFont(g_large_font.first, g_large_font.second);
			const float icon_size = GetLineHeight(g_large_font) * 0.75f;
			const float icon_margin = LayoutScale(8.0f);
			ImRect visible_title_bb(title_bb);
			visible_title_bb.Max.x -= icon_size * (s_show_favorite_icons + s_show_custom_settings_icons) + icon_margin * (s_show_favorite_icons + s_show_custom_settings_icons);
			ImGui::RenderTextClipped(visible_title_bb.Min, visible_title_bb.Max, title.c_str(), title.c_str() + title.size(), nullptr,
				ImVec2(0.0f, 0.0f), &visible_title_bb);
			if (s_show_favorite_icons && entry->is_favorite)
			{
				const ImVec2 star_pos(visible_title_bb.Max.x + icon_margin,
					title_bb.Min.y + (GetLineHeight(g_large_font) - icon_size) * 0.5f);
				ImGui::GetWindowDrawList()->AddText(g_large_font.first, icon_size,
					ImVec2(star_pos.x + LayoutScale(3.0f), star_pos.y + LayoutScale(3.0f)), IM_COL32(0, 0, 0, 200), ICON_PF_STAR);
				ImGui::GetWindowDrawList()->AddText(g_large_font.first, icon_size,
					star_pos, IM_COL32(255, 196, 0, 255), ICON_PF_STAR);
			}
			if (s_show_custom_settings_icons && entry->has_custom_settings)
			{
				const ImVec2 gear_pos(visible_title_bb.Max.x + icon_margin + (icon_size + icon_margin) * s_show_favorite_icons,
					title_bb.Min.y + (GetLineHeight(g_large_font) - icon_size) * 0.5f);
				ImGui::GetWindowDrawList()->AddText(g_large_font.first, icon_size,
					ImVec2(gear_pos.x + LayoutScale(3.0f), gear_pos.y + LayoutScale(3.0f)), IM_COL32(0, 0, 0, 200), ICON_FA_GEAR);
				ImGui::GetWindowDrawList()->AddText(g_large_font.first, icon_size,
					gear_pos, IM_COL32(87, 181, 255, 255), ICON_FA_GEAR);
			}
			ImGui::PopFont();

			if (!summary.empty())
			{
				ImGui::PushFont(g_medium_font.first, g_medium_font.second);
				ImGui::RenderTextClipped(
					summary_bb.Min, summary_bb.Max, summary.c_str(), nullptr, nullptr, ImVec2(0.0f, 0.0f), &summary_bb);
				ImGui::PopFont();
			}

			if (pressed)
				HandleGameListActivate(entry);

			if (hovered)
				selected_entry = entry;

			if (selected_entry &&
				(ImGui::IsItemClicked(ImGuiMouseButton_Right) || ImGui::Shortcut(ImGuiKey_NavGamepadMenu) ||
					ImGui::Shortcut(ImGuiKey_F3)))
			{
				HandleGameListOptions(selected_entry);
			}
		}

		EndMenuButtons();
	}
	EndFullscreenColumnWindow();

	if (BeginFullscreenColumnWindow(-530.0f, 0.0f, "game_list_info", UIPrimaryDarkColor))
	{
		const float img_padding_y = LayoutScale(20.0f);
		// Spacing between each text item
		const float text_spacing_y = LayoutScale(8.0f);
		// Space between title/serial and details, is in addition to text_spacing_y
		const float title_padding_below_y = LayoutScale(12.0f);
		const ImGuiWindow* window = ImGui::GetCurrentWindow();
		const float work_width = window->WorkRect.GetWidth();
		const float start_x = LayoutScale(50.0f);
		const float wrap_pos = LayoutScale(490.0f);
		const std::string_view full_title = selected_entry ? std::string_view(selected_entry->GetTitle(s_prefer_english_titles)) :
		                                                     std::string_view(FSUI_CSTR("No Game Selected"));
		const std::string_view trimmed_title = TrimString(g_large_font, full_title, work_width);
		const SmallString title = SmallString::from_format("{}{}", trimmed_title, trimmed_title.size() == full_title.size() ? "" : g_ellipsis);
		const ImVec2 title_size = g_large_font.first->CalcTextSizeA(g_large_font.second, FLT_MAX, 0.0f, title.c_str());
		// Measure wrapping from the title's centered position.
		const float title_wrap_width = std::max(1.0f, wrap_pos - (work_width - title_size.x) * 0.5f);
		const float title_height =
			g_large_font.first->CalcTextSizeA(g_large_font.second, FLT_MAX, title_wrap_width, title.c_str()).y;
		// The filename can take more than one line.
		const SmallString file_text = selected_entry ? SmallString::from_format(FSUI_FSTR("File: {}"), Path::GetFileName(selected_entry->path)) : SmallString();
		const float file_wrap_width = std::max(1.0f, wrap_pos - start_x);
		const float file_height =
			g_medium_font.first->CalcTextSizeA(g_medium_font.second, FLT_MAX, file_wrap_width, file_text.c_str()).y;
		const float summary_line_height = GetLineHeight(g_medium_font);

		// Leave room for the text below the cover.
		const float title_detail_height =
			title_height + text_spacing_y + // Title
			summary_line_height + text_spacing_y + // Serial
			title_padding_below_y +
			file_height + text_spacing_y + // File
			6.0f * (summary_line_height + text_spacing_y) + // CRC, Region, Compat, Time/Last Played, Size
			LayoutScale(12.0f); // Extra padding

		// Limit cover height to avoid pushing text off the screen
		// Based on ImGui code for WorkRect, with scrolling logic removed
		const float window_height = std::trunc(window->InnerRect.GetHeight() - 2.0f * std::max(window->WindowPadding.y, window->WindowBorderSize));

		const float free_height = window_height - title_detail_height;
		const float img_height = std::clamp(free_height - 2.0f * img_padding_y, 0.0f, LayoutScale(400.0f));

		const ImVec2 image_size = ImVec2(LayoutScale(275.0f), img_height);
		ImGui::SetCursorPos(ImVec2(LayoutScale(128.0f), img_padding_y));

		if (selected_entry)
			DrawGameCover(selected_entry, image_size);
		else
			DrawFallbackCover(image_size);

		const float text_y = img_height + 2.0f * img_padding_y;
		float text_width;

		PushPrimaryColor();
		ImGui::SetCursorPos(ImVec2(start_x, text_y));
		ImGui::PushStyleVar(ImGuiStyleVar_ItemSpacing, ImVec2(0.0f, text_spacing_y));
		ImGui::PushTextWrapPos(wrap_pos);
		ImGui::BeginGroup();

		if (selected_entry)
		{
			// title
			ImGui::PushFont(g_large_font.first, g_large_font.second);
			ImGui::SetCursorPosX((work_width - title_size.x) / 2.0f);
			ImGui::TextWrapped("%s", title.c_str());
			ImGui::PopFont();

			ImGui::PushFont(g_medium_font.first, g_medium_font.second);

			// code
			text_width = ImGui::CalcTextSize(selected_entry->serial.c_str(), nullptr, false, work_width).x;
			ImGui::SetCursorPosX((work_width - text_width) / 2.0f);
			ImGui::TextWrapped("%s", selected_entry->serial.c_str());
			ImGui::SetCursorPosY(ImGui::GetCursorPosY() + title_padding_below_y);

			// file tile
			ImGui::TextWrapped("%s", file_text.c_str());

			// crc
			ImGui::TextUnformatted(TinyString::from_format(FSUI_FSTR("CRC: {:08X}"), selected_entry->crc));

			// region
			{
				std::string flag_texture(fmt::format("icons/flags/{}.svg", GameList::RegionToFlagFilename(selected_entry->region)));
				ImGui::TextUnformatted(FSUI_CSTR("Region: "));
				ImGui::SameLine();
				DrawCachedSvgTextureAsync(flag_texture, LayoutScale(23.0f, 16.0f), SvgScaling::Fit);
				ImGui::SameLine();
				ImGui::Text(" (%s)", GameList::RegionToString(selected_entry->region, true));
			}

			// compatibility
			ImGui::TextUnformatted(FSUI_CSTR("Compatibility: "));
			ImGui::SameLine();
			if (selected_entry->compatibility_rating != GameDatabaseSchema::Compatibility::Unknown)
			{
				DrawSvgTexture(s_game_compatibility_textures[static_cast<u32>(selected_entry->compatibility_rating) - 1].get(), LayoutScale(64.0f, 16.0f));
				ImGui::SameLine();
			}
			ImGui::Text(" (%s)", GameList::EntryCompatibilityRatingToString(selected_entry->compatibility_rating, true));

			// play time
			ImGui::TextUnformatted(
				SmallString::from_format(FSUI_FSTR("Time Played: {}"), GameList::FormatTimespan(selected_entry->total_played_time)));
			ImGui::TextUnformatted(
				SmallString::from_format(FSUI_FSTR("Last Played: {}"), GameList::FormatTimestamp(selected_entry->last_played_time)));

			// size
			ImGui::TextUnformatted(
				SmallString::from_format(FSUI_FSTR("Size: {:.2f} MB"), static_cast<float>(selected_entry->total_size) / 1048576.0f));

			ImGui::PopFont();
		}
		else
		{
			// title
			ImGui::PushFont(g_large_font.first, g_large_font.second);
			ImGui::SetCursorPosX((work_width - title_size.x) / 2.0f);
			ImGui::TextWrapped("%s", title.c_str());
			ImGui::PopFont();
		}

		ImGui::EndGroup();
		ImGui::PopTextWrapPos();
		ImGui::PopStyleVar();
		PopPrimaryColor();
	}
	EndFullscreenColumnWindow();
	EndFullscreenColumns();

	ImGui::PopStyleColor();
}

static ImU32 GetPS5AccentColor(u8 alpha)
{
	if (FullscreenUI::s_ps5_accent_preset == "RoyalGold")
		return IM_COL32(245, 196, 81, alpha);
	if (FullscreenUI::s_ps5_accent_preset == "Crimson")
		return IM_COL32(251, 59, 110, alpha);
	if (FullscreenUI::s_ps5_accent_preset == "Emerald")
		return IM_COL32(52, 211, 153, alpha);
	if (FullscreenUI::s_ps5_accent_preset == "Anniversary30th")
		return IM_COL32(209, 213, 219, alpha);
	return IM_COL32(88, 196, 255, alpha);
}

void FullscreenUI::DrawPS5AmbientBackdrop(const GameList::Entry* focused_entry)
{
	ImDrawList* dl = ImGui::GetBackgroundDrawList();
	const ImVec2 display_size(ImGui::GetIO().DisplaySize);
	const float now = static_cast<float>(ImGui::GetTime());

	// Deep midnight PS5 base gradient
	dl->AddRectFilledMultiColor(
		ImVec2(0.0f, 0.0f), display_size,
		IM_COL32(6, 11, 26, 255), IM_COL32(11, 21, 48, 255),
		IM_COL32(4, 7, 16, 255), IM_COL32(8, 15, 34, 255));

	// Dynamic full-bleed cover art backdrop (or custom wallpaper fallback)
	GSTexture* bg_tex = (s_ps5_dynamic_backdrop && focused_entry) ? GetGameListCover(focused_entry) : nullptr;
	if (!bg_tex && s_custom_background_enabled && s_custom_background_texture)
		bg_tex = s_custom_background_texture.get();

	if (bg_tex)
	{
		const ImVec2 tex_size(static_cast<float>(bg_tex->GetWidth()), static_cast<float>(bg_tex->GetHeight()));
		const ImRect cover_rect = CenterImage(ImRect(ImVec2(0.0f, 0.0f), display_size), tex_size, true);
		const float drift_x = std::sin(now * 0.18f) * LayoutScale(14.0f);
		const float drift_y = std::cos(now * 0.13f) * LayoutScale(8.0f);
		dl->AddImage(reinterpret_cast<ImTextureID>(bg_tex->GetNativeHandle()),
			ImVec2(cover_rect.Min.x + drift_x, cover_rect.Min.y + drift_y),
			ImVec2(cover_rect.Max.x + drift_x, cover_rect.Max.y + drift_y),
			ImVec2(0.0f, 0.0f), ImVec2(1.0f, 1.0f), IM_COL32(255, 255, 255, 115));
	}

	// Flowing PS5 silk light waves
	{
		static constexpr size_t WAVE_SEGMENTS = 36;
		std::array<ImVec2, WAVE_SEGMENTS + 1> wave_pts;
		for (u32 w = 0; w < 2; w++)
		{
			const float base_y = display_size.y * (w == 0 ? 0.36f : 0.62f);
			const float amp = LayoutScale(w == 0 ? 46.0f : 34.0f);
			const float speed = (w == 0) ? 0.55f : -0.42f;
			for (size_t i = 0; i <= WAVE_SEGMENTS; i++)
			{
				const float t = static_cast<float>(i) / static_cast<float>(WAVE_SEGMENTS);
				const float x = t * display_size.x;
				const float y = base_y + std::sin(t * 5.2f + now * speed + static_cast<float>(w) * 1.4f) * amp;
				wave_pts[i] = ImVec2(x, y);
			}
			dl->AddPolyline(wave_pts.data(), static_cast<int>(wave_pts.size()),
				GetPS5AccentColor(w == 0 ? 34 : 24), LayoutScale(w == 0 ? 2.2f : 1.6f), ImDrawFlags_None);
		}
	}

	// PS5 cinematic readability vignette (darker left & bottom for hero text)
	dl->AddRectFilledMultiColor(
		ImVec2(0.0f, 0.0f), display_size,
		IM_COL32(5, 10, 22, 200), IM_COL32(5, 10, 22, 70),
		IM_COL32(4, 7, 15, 210), IM_COL32(4, 7, 15, 245));
	dl->AddRectFilledMultiColor(
		ImVec2(0.0f, display_size.y * 0.45f), display_size,
		IM_COL32(4, 8, 18, 0), IM_COL32(4, 8, 18, 0),
		IM_COL32(3, 6, 14, 245), IM_COL32(3, 6, 14, 252));

	// Subtle PS5 ambient golden/accent stardust particles
	if (s_ps5_show_particles)
	{
		for (u32 i = 0; i < 36; i++)
		{
			const float fi = static_cast<float>(i);
			const float speed = 0.04f + (i % 5) * 0.012f;
			const float px = std::fmod(fi * 0.173f + now * speed * 0.35f, 1.0f) * display_size.x;
			const float py = std::fmod(fi * 0.291f + std::sin(now * 0.4f + fi) * 0.03f, 1.0f) * display_size.y;
			const float pulse = 0.35f + 0.65f * (0.5f + 0.5f * std::sin(now * 1.4f + fi * 1.7f));
			const float radius = LayoutScale(1.2f + (i % 3) * 0.9f);
			const ImU32 col = (i % 3 == 0)
				? IM_COL32(250, 212, 128, static_cast<u8>(pulse * 95.0f))
				: GetPS5AccentColor(static_cast<u8>(pulse * 95.0f));
			dl->AddCircleFilled(ImVec2(px, py), radius, col, 10);
		}
	}
}

void FullscreenUI::DrawPS5Home()
{
	ImGuiIO& io = ImGui::GetIO();
	const ImVec2 display_size(io.DisplaySize);
	const float now = static_cast<float>(ImGui::GetTime());

	// 1. Authentic PS5 Boot Splash on first launch
	if (!s_ps5_boot_dismissed)
	{
		if (s_ps5_boot_start_time < 0.0)
			s_ps5_boot_start_time = ImGui::GetTime();

		const double elapsed = ImGui::GetTime() - s_ps5_boot_start_time;
		if (elapsed >= 2.2 || ImGui::IsMouseClicked(ImGuiMouseButton_Left) ||
			ImGui::IsKeyPressed(ImGuiKey_Enter, false) || ImGui::IsKeyPressed(ImGuiKey_Space, false) ||
			ImGui::IsKeyPressed(ImGuiKey_GamepadFaceDown, false))
		{
			s_ps5_boot_dismissed = true;
		}
		else
		{
			DrawPS5AmbientBackdrop(nullptr);
			ImDrawList* bdl = ImGui::GetBackgroundDrawList();
			const float alpha_scale = (elapsed > 1.7) ? static_cast<float>(std::max(0.0, (2.2 - elapsed) / 0.5)) : 1.0f;
			const u8 a = static_cast<u8>(255.0f * alpha_scale);

			const char* sub = "PLAYSTATION 2 HARDWARE ENGINE";
			const char* brand = "PCS5";
			const char* hint = "Pressione qualquer botao ou aguarde...";
			const ImVec2 sub_sz = g_medium_font.first->CalcTextSizeA(g_medium_font.second, FLT_MAX, 0.0f, sub);
			const ImVec2 br_sz = g_large_font.first->CalcTextSizeA(g_large_font.second * 2.4f, FLT_MAX, 0.0f, brand);
			const ImVec2 hn_sz = g_medium_font.first->CalcTextSizeA(g_medium_font.second, FLT_MAX, 0.0f, hint);

			const float cx = display_size.x * 0.5f;
			const float cy = display_size.y * 0.46f;
			ImGuiFullscreen::AddTextWithShadow(bdl, g_medium_font,
				ImVec2(cx - sub_sz.x * 0.5f, cy - br_sz.y * 0.8f), IM_COL32(165, 192, 228, a), sub);
			ImGuiFullscreen::AddTextWithShadow(bdl, {g_large_font.first, g_large_font.second * 2.4f},
				ImVec2(cx - br_sz.x * 0.5f, cy - br_sz.y * 0.3f), IM_COL32(255, 255, 255, a), brand);
			ImGuiFullscreen::AddTextWithShadow(bdl, g_medium_font,
				ImVec2(cx - hn_sz.x * 0.5f, cy + br_sz.y * 1.15f), IM_COL32(180, 200, 232, static_cast<u8>(a * 0.75f)), hint);
			return;
		}
	}

	const s32 total_slots = static_cast<s32>(s_game_list_sorted_entries.size()) + 1; // Slot 0 = Boas-vindas, 1..N = Jogos
	s_ps5_selected_game_index = std::clamp<s32>(s_ps5_selected_game_index, 0, std::max<s32>(0, total_slots - 1));

	const GameList::Entry* focused_entry = (s_ps5_selected_game_index >= 1 && s_ps5_home_tab == 0 &&
											static_cast<size_t>(s_ps5_selected_game_index - 1) < s_game_list_sorted_entries.size())
		? s_game_list_sorted_entries[static_cast<size_t>(s_ps5_selected_game_index - 1)]
		: nullptr;

	DrawPS5AmbientBackdrop(focused_entry);

	// L1 / R1 switches Jogos <-> Midia & Sistema tabs
	if (ImGui::IsKeyPressed(ImGuiKey_GamepadL1, false))
		s_ps5_home_tab = 0;
	else if (ImGui::IsKeyPressed(ImGuiKey_GamepadR1, false))
		s_ps5_home_tab = 1;

	const float pad_x = LayoutScale(48.0f);
	const float top_bar_h = LayoutScale(72.0f);

	// Top PS5 Navigation Bar
	if (BeginFullscreenWindow(ImVec2(0.0f, 0.0f), ImVec2(display_size.x, top_bar_h), "ps5_topbar",
			ImVec4(0.0f, 0.0f, 0.0f, 0.0f), 0.0f, ImVec2(0.0f, 0.0f), ImGuiWindowFlags_NoBackground | ImGuiWindowFlags_NoNav))
	{
		ImDrawList* dl = ImGui::GetWindowDrawList();
		const float text_y = LayoutScale(24.0f);

		const char* tab_games = "Jogos";
		const char* tab_media = "Midia & Sistema";
		const ImU32 active_col = IM_COL32(255, 255, 255, 255);
		const ImU32 inactive_col = IM_COL32(160, 178, 206, 200);

		const ImVec2 games_pos(pad_x, text_y);
		const ImVec2 games_sz = g_large_font.first->CalcTextSizeA(g_large_font.second, FLT_MAX, 0.0f, tab_games);
		ImGui::SetCursorScreenPos(games_pos);
		if (ImGui::InvisibleButton("##ps5_tab_games", games_sz))
			s_ps5_home_tab = 0;
		ImGuiFullscreen::AddTextWithShadow(dl, g_large_font, games_pos, s_ps5_home_tab == 0 ? active_col : inactive_col, tab_games);

		const ImVec2 media_pos(games_pos.x + games_sz.x + LayoutScale(32.0f), text_y);
		const ImVec2 media_sz = g_large_font.first->CalcTextSizeA(g_large_font.second, FLT_MAX, 0.0f, tab_media);
		ImGui::SetCursorScreenPos(media_pos);
		if (ImGui::InvisibleButton("##ps5_tab_media", media_sz))
			s_ps5_home_tab = 1;
		ImGuiFullscreen::AddTextWithShadow(dl, g_large_font, media_pos, s_ps5_home_tab == 1 ? active_col : inactive_col, tab_media);

		// Right-side status: Clock, Avatar, Settings gear, Refresh, Power
		char time_buf[64] = {};
		const std::time_t now_t = std::time(nullptr);
		std::tm tm_local = {};
#ifdef _MSC_VER
		localtime_s(&tm_local, &now_t);
#else
		localtime_r(&now_t, &tm_local);
#endif
		std::strftime(time_buf, sizeof(time_buf), "%H:%M", &tm_local);
		const ImVec2 time_sz = g_large_font.first->CalcTextSizeA(g_large_font.second, FLT_MAX, 0.0f, time_buf);
		const ImVec2 time_pos(display_size.x - pad_x - time_sz.x, text_y);
		ImGuiFullscreen::AddTextWithShadow(dl, g_large_font, time_pos, active_col, time_buf);

		const float icon_btn_sz = LayoutScale(34.0f);
		const ImVec2 pwr_pos(time_pos.x - LayoutScale(22.0f) - icon_btn_sz, text_y - LayoutScale(4.0f));
		ImGui::SetCursorScreenPos(pwr_pos);
		if (ImGui::InvisibleButton("##ps5_top_power", ImVec2(icon_btn_sz, icon_btn_sz)))
			s_ps5_power_menu_open = !s_ps5_power_menu_open;
		const bool pwr_hov = ImGui::IsItemHovered();
		dl->AddCircleFilled(pwr_pos + ImVec2(icon_btn_sz * 0.5f, icon_btn_sz * 0.5f), icon_btn_sz * 0.5f,
			pwr_hov ? IM_COL32(239, 68, 68, 120) : IM_COL32(255, 255, 255, 22), 24);
		ImGuiFullscreen::AddTextWithShadow(dl, g_medium_font,
			pwr_pos + ImVec2(LayoutScale(9.0f), LayoutScale(9.0f)), active_col, ICON_FA_POWER_OFF);

		const ImVec2 settings_pos(pwr_pos.x - LayoutScale(12.0f) - icon_btn_sz, pwr_pos.y);
		ImGui::SetCursorScreenPos(settings_pos);
		if (ImGui::InvisibleButton("##ps5_top_settings", ImVec2(icon_btn_sz, icon_btn_sz)))
			SwitchToSettings();
		const bool settings_hov = ImGui::IsItemHovered();
		dl->AddCircleFilled(settings_pos + ImVec2(icon_btn_sz * 0.5f, icon_btn_sz * 0.5f), icon_btn_sz * 0.5f,
			settings_hov ? IM_COL32(255, 255, 255, 55) : IM_COL32(255, 255, 255, 22), 24);
		ImGuiFullscreen::AddTextWithShadow(dl, g_medium_font,
			settings_pos + ImVec2(LayoutScale(9.0f), LayoutScale(9.0f)), active_col, ICON_FA_GEAR);

		const ImVec2 scan_pos(settings_pos.x - LayoutScale(12.0f) - icon_btn_sz, settings_pos.y);
		ImGui::SetCursorScreenPos(scan_pos);
		if (ImGui::InvisibleButton("##ps5_top_scan", ImVec2(icon_btn_sz, icon_btn_sz)))
		{
			ShowToast(std::string(), "Escaneando jogos PS2...", 4.0f);
			Host::RefreshGameListAsync(false);
		}
		const bool scan_hov = ImGui::IsItemHovered();
		dl->AddCircleFilled(scan_pos + ImVec2(icon_btn_sz * 0.5f, icon_btn_sz * 0.5f), icon_btn_sz * 0.5f,
			scan_hov ? IM_COL32(255, 255, 255, 55) : IM_COL32(255, 255, 255, 22), 24);
		ImGuiFullscreen::AddTextWithShadow(dl, g_medium_font,
			scan_pos + ImVec2(LayoutScale(9.0f), LayoutScale(9.0f)), active_col, ICON_FA_ROTATE);
	}
	EndFullscreenWindow();

	// Main PS5 Canvas Window
	const float main_y = top_bar_h + LayoutScale(6.0f);
	const float main_h = display_size.y - main_y - LayoutScale(LAYOUT_FOOTER_HEIGHT);
	if (BeginFullscreenWindow(ImVec2(0.0f, main_y), ImVec2(display_size.x, main_h), "ps5_home_canvas",
			ImVec4(0.0f, 0.0f, 0.0f, 0.0f), 0.0f, ImVec2(0.0f, 0.0f), ImGuiWindowFlags_NoBackground))
	{
		if (!AreAnyDialogsOpen() && WantsToCloseMenu())
			s_ps5_power_menu_open = !s_ps5_power_menu_open;

		ResetFocusHere();
		ImDrawList* dl = ImGui::GetWindowDrawList();

		if (s_ps5_home_tab == 0)
		{
			// Horizontal PS5 Game Carousel Strip (Slot 0 = Boas-vindas, Slots 1..N = Jogos)
			const float tile_base = LayoutScale(116.0f * s_ps5_tile_scale);
			const float tile_focus = LayoutScale(150.0f * s_ps5_tile_scale);
			const float tile_gap = LayoutScale(16.0f);
			const float strip_h = tile_focus + LayoutScale(34.0f);

			ImGui::SetCursorPos(ImVec2(pad_x, LayoutScale(8.0f)));
			ImGui::PushStyleColor(ImGuiCol_ChildBg, ImVec4(0.0f, 0.0f, 0.0f, 0.0f));
			if (ImGui::BeginChild("##ps5_carousel", ImVec2(display_size.x - pad_x * 1.2f, strip_h), false,
					ImGuiWindowFlags_HorizontalScrollbar | ImGuiWindowFlags_NoBackground))
			{
				ImDrawList* cdl = ImGui::GetWindowDrawList();
				const float pulse = 0.55f + 0.45f * std::sin(now * 3.0f);

				// Slot 0: Boas-vindas tile with authentic 2x2 PlayStation Shapes
				{
					const bool is_sel0 = (s_ps5_selected_game_index == 0);
					const float sz0 = is_sel0 ? tile_focus : tile_base;
					const float y_off0 = is_sel0 ? LayoutScale(4.0f) : (tile_focus - tile_base) * 0.5f + LayoutScale(4.0f);
					ImGui::SetCursorPosY(y_off0);
					const ImVec2 pos0 = ImGui::GetCursorScreenPos();
					const ImVec2 max0(pos0.x + sz0, pos0.y + sz0);

					ImGui::PushID(0);
					const bool clk0 = ImGui::InvisibleButton("##ps5_welcome_tile", ImVec2(sz0, sz0));
					if (ImGui::IsItemFocused() || ImGui::IsItemHovered())
						s_ps5_selected_game_index = 0;
					if (clk0 && !s_game_list_sorted_entries.empty())
						s_ps5_selected_game_index = 1;

					const float rounding = LayoutScale(18.0f);
					cdl->AddRectFilled(pos0 + LayoutScale(0.0f, 8.0f), max0 + LayoutScale(0.0f, 10.0f),
						IM_COL32(0, 0, 0, is_sel0 ? 160 : 95), rounding);
					cdl->AddRectFilled(pos0, max0, IM_COL32(16, 22, 36, 240), rounding);

					// 2x2 PS Shapes (Triangle, Square, Cross, Circle)
					const float cx = (pos0.x + max0.x) * 0.5f;
					const float cy = (pos0.y + max0.y) * 0.5f;
					const float off = sz0 * 0.145f;
					const float sr = sz0 * 0.085f;
					const float st = LayoutScale(2.6f);
					const ImU32 sc = IM_COL32(255, 255, 255, 245);
					// Top-Left: Square
					cdl->AddRect(ImVec2(cx - off - sr, cy - off - sr), ImVec2(cx - off + sr, cy - off + sr), sc, LayoutScale(2.0f), st);
					// Top-Right: Triangle
					{
						const ImVec2 t1(cx + off, cy - off - sr);
						const ImVec2 t2(cx + off + sr, cy - off + sr);
						const ImVec2 t3(cx + off - sr, cy - off + sr);
						cdl->AddTriangle(t1, t2, t3, sc, st);
					}
					// Bottom-Left: Cross
					cdl->AddLine(ImVec2(cx - off - sr, cy + off - sr), ImVec2(cx - off + sr, cy + off + sr), sc, st);
					cdl->AddLine(ImVec2(cx - off + sr, cy + off - sr), ImVec2(cx - off - sr, cy + off + sr), sc, st);
					// Bottom-Right: Circle
					cdl->AddCircle(ImVec2(cx + off, cy + off), sr, sc, 20, st);

					if (is_sel0)
					{
						const float ring_gap = LayoutScale(6.0f);
						cdl->AddRect(pos0 - ImVec2(ring_gap, ring_gap), max0 + ImVec2(ring_gap, ring_gap),
							IM_COL32(255, 255, 255, static_cast<u8>(185.0f + 70.0f * pulse)), rounding + LayoutScale(5.0f), LayoutScale(2.5f));
					}
					else
					{
						cdl->AddRect(pos0, max0, IM_COL32(255, 255, 255, 36), rounding, LayoutScale(1.0f));
					}
					ImGui::PopID();
				}

				// Slots 1..N: Game Tiles
				for (s32 i = 0; i < static_cast<s32>(s_game_list_sorted_entries.size()); i++)
				{
					const s32 slot_idx = i + 1;
					const GameList::Entry* entry = s_game_list_sorted_entries[static_cast<size_t>(i)];
					const bool is_selected = (slot_idx == s_ps5_selected_game_index);
					const float sz = is_selected ? tile_focus : tile_base;
					const float y_off = is_selected ? LayoutScale(4.0f) : (tile_focus - tile_base) * 0.5f + LayoutScale(4.0f);

					ImGui::SameLine(0.0f, tile_gap);
					ImGui::SetCursorPosY(y_off);
					const ImVec2 pos = ImGui::GetCursorScreenPos();
					const ImVec2 p_max(pos.x + sz, pos.y + sz);

					ImGui::PushID(slot_idx);
					const bool clicked = ImGui::InvisibleButton("##ps5_tile", ImVec2(sz, sz));
					const bool focused_or_hov = ImGui::IsItemFocused() || ImGui::IsItemHovered();
					if (focused_or_hov)
						s_ps5_selected_game_index = slot_idx;

					const float rounding = LayoutScale(18.0f);
					cdl->AddRectFilled(pos + LayoutScale(0.0f, 8.0f), p_max + LayoutScale(0.0f, 10.0f),
						IM_COL32(0, 0, 0, is_selected ? 160 : 95), rounding);
					cdl->AddRectFilled(pos, p_max, IM_COL32(18, 28, 48, 235), rounding);
					DrawGameCover(entry, cdl, pos + LayoutScale(3.0f, 3.0f), p_max - LayoutScale(3.0f, 3.0f));

					if (is_selected)
					{
						const float ring_gap = LayoutScale(6.0f);
						cdl->AddRect(pos - ImVec2(ring_gap, ring_gap), p_max + ImVec2(ring_gap, ring_gap),
							IM_COL32(255, 255, 255, static_cast<u8>(185.0f + 70.0f * pulse)), rounding + LayoutScale(5.0f), LayoutScale(2.5f));
						cdl->AddRect(pos - ImVec2(ring_gap + LayoutScale(2.0f), ring_gap + LayoutScale(2.0f)),
							p_max + ImVec2(ring_gap + LayoutScale(2.0f), ring_gap + LayoutScale(2.0f)),
							IM_COL32(255, 255, 255, static_cast<u8>(45.0f + 35.0f * pulse)), rounding + LayoutScale(7.0f), LayoutScale(4.0f));
					}
					else
					{
						cdl->AddRect(pos, p_max, IM_COL32(255, 255, 255, 32), rounding, LayoutScale(1.0f));
					}

					if (s_show_favorite_icons && entry->is_favorite)
					{
						cdl->AddText(g_medium_font.first, LayoutScale(16.0f),
							ImVec2(p_max.x - LayoutScale(24.0f), pos.y + LayoutScale(8.0f)),
							IM_COL32(255, 204, 0, 255), ICON_PF_STAR);
					}

					if (clicked)
					{
						HandleGameListActivate(entry);
					}
					else if (focused_or_hov && (ImGui::IsItemClicked(ImGuiMouseButton_Right) || ImGui::Shortcut(ImGuiKey_NavGamepadMenu) ||
												   ImGui::Shortcut(ImGuiKey_F3)))
					{
						HandleGameListOptions(entry);
					}
					ImGui::PopID();
				}

				// End-of-strip "Biblioteca" PS5 tile
				ImGui::SameLine(0.0f, tile_gap);
				ImGui::SetCursorPosY((tile_focus - tile_base) * 0.5f + LayoutScale(4.0f));
				const ImVec2 lib_pos = ImGui::GetCursorScreenPos();
				const ImVec2 lib_max(lib_pos.x + tile_base, lib_pos.y + tile_base);
				if (ImGui::InvisibleButton("##ps5_tile_library", ImVec2(tile_base, tile_base)))
					s_game_list_view = GameListView::Grid;
				const bool lib_hov = ImGui::IsItemHovered() || ImGui::IsItemFocused();
				cdl->AddRectFilled(lib_pos, lib_max, lib_hov ? IM_COL32(30, 52, 92, 235) : IM_COL32(16, 26, 46, 210), LayoutScale(18.0f));
				cdl->AddRect(lib_pos, lib_max, lib_hov ? IM_COL32(255, 255, 255, 240) : IM_COL32(255, 255, 255, 55), LayoutScale(18.0f), LayoutScale(2.0f));
				ImGuiFullscreen::AddTextWithShadow(cdl, g_large_font,
					lib_pos + ImVec2(tile_base * 0.5f - LayoutScale(12.0f), tile_base * 0.30f), IM_COL32(255, 255, 255, 240), ICON_FA_BORDER_ALL);
				ImGuiFullscreen::AddTextWithShadow(cdl, g_medium_font,
					lib_pos + ImVec2(LayoutScale(18.0f), tile_base * 0.62f), IM_COL32(220, 232, 250, 230), "Biblioteca");
			}
			ImGui::EndChild();
			ImGui::PopStyleColor();

			// Strip active name right below strip
			const float label_y = main_y + strip_h + LayoutScale(4.0f);
			if (s_ps5_selected_game_index == 0)
			{
				ImGuiFullscreen::AddTextWithShadow(dl, g_large_font, ImVec2(pad_x, label_y),
					IM_COL32(235, 244, 255, 245), "Boas-vindas");

				// Authentic PS5 Welcome Hub Floating Widget Cards across bottom
				const float area_w = display_size.x - pad_x * 2.0f;
				const float gap = LayoutScale(16.0f);
				const float card_h = LayoutScale(168.0f);
				const float card_w = (area_w - gap * 3.0f) * 0.25f;
				const float cards_y = display_size.y - LayoutScale(LAYOUT_FOOTER_HEIGHT) - card_h - LayoutScale(28.0f);

				// Card 1: Trofeus & Jogos
				{
					const ImVec2 cp(pad_x, cards_y);
					const ImVec2 cm(cp.x + card_w, cp.y + card_h);
					ImGui::SetCursorScreenPos(cp);
					if (ImGui::InvisibleButton("##wh_trophies", ImVec2(card_w, card_h)))
						s_game_list_view = GameListView::Grid;
					const bool hov = ImGui::IsItemHovered() || ImGui::IsItemFocused();
					dl->AddRectFilled(cp, cm, hov ? IM_COL32(24, 34, 58, 232) : IM_COL32(14, 18, 30, 210), LayoutScale(16.0f));
					dl->AddRect(cp, cm, hov ? IM_COL32(255, 255, 255, 220) : IM_COL32(255, 255, 255, 34), LayoutScale(16.0f), LayoutScale(hov ? 2.0f : 1.0f));
					ImGuiFullscreen::AddTextWithShadow(dl, g_medium_font, cp + LayoutScale(18.0f, 16.0f), GetPS5AccentColor(255), ICON_FA_TROPHY "  Trofeus & Jogos");
					SmallString cnt_str;
					cnt_str.format("{} jogo(s) na biblioteca", s_game_list_sorted_entries.size());
					ImGuiFullscreen::AddTextWithShadow(dl, g_large_font, cp + LayoutScale(18.0f, 52.0f), IM_COL32(255, 255, 255, 255), cnt_str.c_str());
					ImGuiFullscreen::AddTextWithShadow(dl, g_medium_font, cp + LayoutScale(18.0f, 126.0f), IM_COL32(170, 190, 220, 220), "Clique para abrir grade completa");
				}

				// Card 2: BIOS PS2
				{
					const ImVec2 cp(pad_x + (card_w + gap), cards_y);
					const ImVec2 cm(cp.x + card_w, cp.y + card_h);
					ImGui::SetCursorScreenPos(cp);
					if (ImGui::InvisibleButton("##wh_bios", ImVec2(card_w, card_h)))
					{
						s_settings_page = SettingsPage::BIOS;
						SwitchToSettings();
					}
					const bool hov = ImGui::IsItemHovered() || ImGui::IsItemFocused();
					dl->AddRectFilled(cp, cm, hov ? IM_COL32(24, 34, 58, 232) : IM_COL32(14, 18, 30, 210), LayoutScale(16.0f));
					dl->AddRect(cp, cm, hov ? IM_COL32(255, 255, 255, 220) : IM_COL32(255, 255, 255, 34), LayoutScale(16.0f), LayoutScale(hov ? 2.0f : 1.0f));
					ImGuiFullscreen::AddTextWithShadow(dl, g_medium_font, cp + LayoutScale(18.0f, 16.0f), IM_COL32(74, 222, 128, 255), ICON_FA_MICROCHIP "  BIOS PlayStation 2");
					const std::string bios_full = EmuConfig.FullpathToBios();
					const std::string_view bios_name = bios_full.empty() ? std::string_view("Selecionar BIOS") : Path::GetFileName(bios_full);
					ImGuiFullscreen::AddTextWithShadow(dl, g_medium_font, cp + LayoutScale(18.0f, 54.0f), IM_COL32(255, 255, 255, 255),
						bios_name.data(), bios_name.data() + bios_name.size());
					ImGuiFullscreen::AddTextWithShadow(dl, g_medium_font, cp + LayoutScale(18.0f, 126.0f), IM_COL32(170, 190, 220, 220),
						bios_full.empty() ? "Toque para escolher pasta" : "Pronta no núcleo PCS5");
				}

				// Card 3: Controle (Anel Verde PS5)
				{
					const ImVec2 cp(pad_x + (card_w + gap) * 2.0f, cards_y);
					const ImVec2 cm(cp.x + card_w, cp.y + card_h);
					ImGui::SetCursorScreenPos(cp);
					if (ImGui::InvisibleButton("##wh_pad", ImVec2(card_w, card_h)))
					{
						s_settings_page = SettingsPage::Controller;
						SwitchToSettings();
					}
					const bool hov = ImGui::IsItemHovered() || ImGui::IsItemFocused();
					dl->AddRectFilled(cp, cm, hov ? IM_COL32(24, 34, 58, 232) : IM_COL32(14, 18, 30, 210), LayoutScale(16.0f));
					dl->AddRect(cp, cm, hov ? IM_COL32(255, 255, 255, 220) : IM_COL32(255, 255, 255, 34), LayoutScale(16.0f), LayoutScale(hov ? 2.0f : 1.0f));
					const ImVec2 ring_c(cp.x + LayoutScale(46.0f), cp.y + card_h * 0.5f);
					const float ring_r = LayoutScale(28.0f);
					dl->AddCircleFilled(ring_c, ring_r, IM_COL32(8, 14, 24, 230), 28);
					dl->AddCircle(ring_c, ring_r, IM_COL32(34, 197, 94, 255), 28, LayoutScale(3.5f));
					ImGuiFullscreen::AddTextWithShadow(dl, g_medium_font, ring_c - LayoutScale(10.0f, 8.0f), IM_COL32(255, 255, 255, 255), ICON_FA_GAMEPAD);
					ImGuiFullscreen::AddTextWithShadow(dl, g_medium_font, cp + LayoutScale(88.0f, 48.0f), IM_COL32(255, 255, 255, 255), "Controles Ativos");
					ImGuiFullscreen::AddTextWithShadow(dl, g_medium_font, cp + LayoutScale(88.0f, 78.0f), IM_COL32(170, 190, 220, 220),
						IsGamepadInputSource() ? "DualSense / Xbox / USB" : "Teclado + Gamepad");
				}

				// Card 4: Motor Grafico PCS5
				{
					const ImVec2 cp(pad_x + (card_w + gap) * 3.0f, cards_y);
					const ImVec2 cm(cp.x + card_w, cp.y + card_h);
					ImGui::SetCursorScreenPos(cp);
					if (ImGui::InvisibleButton("##wh_engine", ImVec2(card_w, card_h)))
					{
						s_settings_page = SettingsPage::Graphics;
						SwitchToSettings();
					}
					const bool hov = ImGui::IsItemHovered() || ImGui::IsItemFocused();
					dl->AddRectFilled(cp, cm, hov ? IM_COL32(24, 34, 58, 232) : IM_COL32(14, 18, 30, 210), LayoutScale(16.0f));
					dl->AddRect(cp, cm, hov ? IM_COL32(255, 255, 255, 220) : IM_COL32(255, 255, 255, 34), LayoutScale(16.0f), LayoutScale(hov ? 2.0f : 1.0f));
					ImGuiFullscreen::AddTextWithShadow(dl, g_medium_font, cp + LayoutScale(18.0f, 16.0f), GetPS5AccentColor(255), ICON_FA_SLIDERS "  Motor Grafico PCS5");
					SmallString gfx_line;
					gfx_line.format("{} • {:.0f}x", Pcsx2Config::GSOptions::GetRendererName(GSConfig.Renderer), GSConfig.UpscaleMultiplier);
					ImGuiFullscreen::AddTextWithShadow(dl, g_large_font, cp + LayoutScale(18.0f, 52.0f), IM_COL32(255, 255, 255, 255), gfx_line.c_str());
					ImGuiFullscreen::AddTextWithShadow(dl, g_medium_font, cp + LayoutScale(18.0f, 126.0f), IM_COL32(170, 190, 220, 220), "Clique para ajustar graficos");
				}
			}
			else if (focused_entry)
			{
				const float hero_y = label_y + LayoutScale(56.0f);
				const std::string_view title_sv = focused_entry->GetTitle(s_prefer_english_titles);
				const ImVec2 title_pos(pad_x, hero_y);

				// PS2 Platform pill
				const ImVec2 badge_min(pad_x, hero_y - LayoutScale(34.0f));
				const ImVec2 badge_max(pad_x + LayoutScale(58.0f), hero_y - LayoutScale(10.0f));
				dl->AddRectFilled(badge_min, badge_max, IM_COL32(255, 255, 255, 235), LayoutScale(6.0f));
				dl->AddText(g_medium_font.first, g_medium_font.second,
					badge_min + LayoutScale(14.0f, 3.0f), IM_COL32(6, 11, 24, 255), "PS2");

				SmallString meta_str;
				meta_str.format("{}  •  {}", focused_entry->serial.empty() ? "ISO" : focused_entry->serial,
					GameList::RegionToString(focused_entry->region, true));
				ImGuiFullscreen::AddTextWithShadow(dl, g_medium_font,
					ImVec2(badge_max.x + LayoutScale(14.0f), badge_min.y + LayoutScale(3.0f)),
					IM_COL32(200, 218, 242, 230), meta_str.c_str());

				ImGuiFullscreen::AddTextWithShadow(dl, {g_large_font.first, g_large_font.second * 1.65f},
					title_pos, IM_COL32(255, 255, 255, 255), title_sv.data(), title_sv.data() + title_sv.size());

				const std::time_t played = GameList::GetCachedPlayedTimeForSerial(focused_entry->serial);
				SmallString time_line;
				if (played > 0)
					time_line.format("Tempo jogado: {}", GameList::FormatTimespan(played, true));
				else
					time_line.assign("Pronto para iniciar");
				ImGuiFullscreen::AddTextWithShadow(dl, g_medium_font,
					ImVec2(pad_x, title_pos.y + g_large_font.second * 1.95f),
					IM_COL32(175, 198, 228, 235), time_line.c_str());

				const float cta_y = title_pos.y + g_large_font.second * 1.95f + LayoutScale(42.0f);
				const ImVec2 play_sz(LayoutScale(210.0f), LayoutScale(52.0f));
				const ImVec2 play_pos(pad_x, cta_y);

				ImGui::SetCursorScreenPos(play_pos);
				if (ImGui::InvisibleButton("##ps5_play_cta", play_sz))
					HandleGameListActivate(focused_entry);
				const bool play_hov = ImGui::IsItemHovered() || ImGui::IsItemFocused();
				dl->AddRectFilled(play_pos, play_pos + play_sz,
					play_hov ? IM_COL32(255, 255, 255, 255) : IM_COL32(240, 245, 252, 235), play_sz.y * 0.5f);
				if (play_hov)
					dl->AddRect(play_pos - LayoutScale(3.0f, 3.0f), play_pos + play_sz + LayoutScale(3.0f, 3.0f),
						GetPS5AccentColor(235), (play_sz.y + LayoutScale(6.0f)) * 0.5f, LayoutScale(2.5f));
				SmallString play_label_buf;
				if (IsGamepadInputSource())
				{
					const auto glyphs = GetGamepadGlyphs();
					play_label_buf.format("{}  Jogar", glyphs.confirm(ImGui::GetIO().ConfigNavSwapGamepadButtons));
				}
				else
				{
					play_label_buf.assign("Jogar");
				}
				const char* play_label = play_label_buf.c_str();
				const ImVec2 play_txt_sz = g_large_font.first->CalcTextSizeA(g_large_font.second, FLT_MAX, 0.0f, play_label);
				dl->AddText(g_large_font.first, g_large_font.second,
					ImVec2(play_pos.x + (play_sz.x - play_txt_sz.x) * 0.5f, play_pos.y + (play_sz.y - play_txt_sz.y) * 0.5f),
					IM_COL32(8, 12, 24, 255), play_label);

				const ImVec2 opt_pos(play_pos.x + play_sz.x + LayoutScale(16.0f), cta_y);
				const ImVec2 opt_sz(LayoutScale(52.0f), LayoutScale(52.0f));
				ImGui::SetCursorScreenPos(opt_pos);
				if (ImGui::InvisibleButton("##ps5_options_cta", opt_sz))
					HandleGameListOptions(focused_entry);
				const bool opt_hov = ImGui::IsItemHovered() || ImGui::IsItemFocused();
				dl->AddCircleFilled(opt_pos + ImVec2(opt_sz.x * 0.5f, opt_sz.y * 0.5f), opt_sz.x * 0.5f,
					opt_hov ? IM_COL32(255, 255, 255, 80) : IM_COL32(255, 255, 255, 36), 32);
				ImGuiFullscreen::AddTextWithShadow(dl, g_large_font,
					opt_pos + LayoutScale(14.0f, 13.0f), IM_COL32(255, 255, 255, 255), ICON_FA_ELLIPSIS);

				const ImVec2 cfg_pos(opt_pos.x + opt_sz.x + LayoutScale(12.0f), cta_y);
				ImGui::SetCursorScreenPos(cfg_pos);
				if (ImGui::InvisibleButton("##ps5_game_props_cta", opt_sz))
					SwitchToGameSettings(focused_entry);
				const bool cfg_hov = ImGui::IsItemHovered() || ImGui::IsItemFocused();
				dl->AddCircleFilled(cfg_pos + ImVec2(opt_sz.x * 0.5f, opt_sz.y * 0.5f), opt_sz.x * 0.5f,
					cfg_hov ? IM_COL32(255, 255, 255, 80) : IM_COL32(255, 255, 255, 36), 32);
				ImGuiFullscreen::AddTextWithShadow(dl, g_large_font,
					cfg_pos + LayoutScale(14.0f, 13.0f), IM_COL32(255, 255, 255, 255), ICON_FA_SLIDERS);

				// Bottom-Right PS5 Progress & Playtime Frosted Widget
				const ImVec2 wid_sz(LayoutScale(320.0f), LayoutScale(104.0f));
				const ImVec2 wid_pos(display_size.x - pad_x - wid_sz.x, cta_y - LayoutScale(46.0f));
				if (s_ps5_show_progress_card && wid_pos.x > cfg_pos.x + opt_sz.x + LayoutScale(24.0f))
				{
					dl->AddRectFilled(wid_pos, wid_pos + wid_sz, IM_COL32(16, 20, 30, 195), LayoutScale(16.0f));
					dl->AddRect(wid_pos, wid_pos + wid_sz, IM_COL32(255, 255, 255, 38), LayoutScale(16.0f), LayoutScale(1.0f));
					ImGuiFullscreen::AddTextWithShadow(dl, g_medium_font,
						wid_pos + LayoutScale(18.0f, 14.0f), IM_COL32(168, 184, 208, 220), "TEMPO DE JOGO");
					ImGuiFullscreen::AddTextWithShadow(dl, g_large_font,
						wid_pos + LayoutScale(18.0f, 38.0f), IM_COL32(255, 255, 255, 255),
						played > 0 ? GameList::FormatTimespan(played, true).c_str() : "Novo Jogo");
					ImGuiFullscreen::AddTextWithShadow(dl, g_medium_font,
						wid_pos + LayoutScale(18.0f, 74.0f), GetPS5AccentColor(235),
						focused_entry->has_custom_settings ? "Perfil Personalizado Ativo" : "Perfil Global PCS5");
				}
			}
		}
		else
		{
			// Midia & Sistema Tab (100% Native C++ PCS5 Actions — zero legacy Qt window)
			const float card_w = LayoutScale(230.0f);
			const float card_h = LayoutScale(156.0f);
			const float card_gap = LayoutScale(22.0f);
			const float start_y = main_y + LayoutScale(56.0f);

			struct MediaCard
			{
				const char* id;
				const char* icon;
				const char* title;
				const char* sub;
				std::function<void()> action;
			};

			const std::array<MediaCard, 5> cards = {{
				{"##ps5_m_bios", ICON_FA_MICROCHIP, "Iniciar BIOS PS2", "Menu classico do PS2", []() { DoStartBIOS(); }},
				{"##ps5_m_file", ICON_FA_FOLDER_OPEN, "Iniciar Arquivo", "Abrir ISO / CHD / ELF", []() { DoStartFile(); }},
				{"##ps5_m_covers", ICON_FA_DOWNLOAD, "Baixar Capas", "Atualizar capas dos jogos", []() { OpenCoverDownloaderWindow(); }},
				{"##ps5_m_cfg", ICON_FA_GEAR, "Configuracoes", "Graficos, Controles e BIOS", []() { SwitchToSettings(); }},
				{"##ps5_m_pwr", ICON_FA_POWER_OFF, "Desligar PCS5", "Encerrar emulador", []() { Host::RequestExitApplication(false); }},
			}};

			for (size_t i = 0; i < cards.size(); i++)
			{
				const ImVec2 pos(pad_x + static_cast<float>(i) * (card_w + card_gap), start_y);
				if (pos.x + card_w > display_size.x - pad_x * 0.5f)
					break;
				ImGui::SetCursorScreenPos(pos);
				if (ImGui::InvisibleButton(cards[i].id, ImVec2(card_w, card_h)))
					cards[i].action();
				const bool hov = ImGui::IsItemHovered() || ImGui::IsItemFocused();
				const float r = LayoutScale(18.0f);
				dl->AddRectFilled(pos, pos + ImVec2(card_w, card_h),
					hov ? IM_COL32(28, 48, 86, 235) : IM_COL32(14, 23, 42, 215), r);
				dl->AddRect(pos, pos + ImVec2(card_w, card_h),
					hov ? IM_COL32(255, 255, 255, 240) : IM_COL32(255, 255, 255, 45), r, LayoutScale(hov ? 2.5f : 1.0f));
				ImGuiFullscreen::AddTextWithShadow(dl, {g_large_font.first, g_large_font.second * 1.4f},
					pos + LayoutScale(22.0f, 22.0f), GetPS5AccentColor(255), cards[i].icon);
				ImGuiFullscreen::AddTextWithShadow(dl, g_large_font,
					pos + LayoutScale(22.0f, 76.0f), IM_COL32(255, 255, 255, 255), cards[i].title);
				ImGuiFullscreen::AddTextWithShadow(dl, g_medium_font,
					pos + LayoutScale(22.0f, 110.0f), IM_COL32(170, 192, 224, 220), cards[i].sub);
			}
		}
	}
	EndFullscreenWindow();

	// Centered PS5 Power Modal (replaces old Landing/Desktop exit prompt)
	if (s_ps5_power_menu_open)
	{
		const ImVec2 pwr_sz(LayoutScale(440.0f), LayoutScale(250.0f));
		const ImVec2 pwr_pos((display_size.x - pwr_sz.x) * 0.5f, (display_size.y - pwr_sz.y) * 0.5f);
		if (BeginFullscreenWindow(pwr_pos, pwr_sz, "ps5_power_modal", HEX_TO_IMVEC4(0x0b1326, 0xf4), LayoutScale(20.0f), ImVec2(18.0f, 18.0f)))
		{
			ResetFocusHere();
			ImGuiFullscreen::AddTextWithShadow(ImGui::GetWindowDrawList(), g_large_font,
				ImGui::GetCursorScreenPos(), IM_COL32(255, 255, 255, 255), "Opcoes de Energia PCS5");
			ImGui::Dummy(LayoutScale(0.0f, 36.0f));
			BeginMenuButtons(3, 0.0f, LAYOUT_MENU_BUTTON_X_PADDING, LAYOUT_MENU_BUTTON_Y_PADDING, LAYOUT_MENU_BUTTON_HEIGHT_NO_SUMMARY);
			if (ActiveButton(ICON_FA_GEAR "  Abrir Configuracoes PCS5", false))
			{
				s_ps5_power_menu_open = false;
				SwitchToSettings();
			}
			if (ActiveButton(ICON_FA_POWER_OFF "  Desligar Emulador PCS5", false))
			{
				s_ps5_power_menu_open = false;
				Host::RequestExitApplication(false);
			}
			if (ActiveButton("Cancelar", false) || WantsToCloseMenu())
				s_ps5_power_menu_open = false;
			EndMenuButtons();
		}
		EndFullscreenWindow();
	}
}

void FullscreenUI::DrawPS5ControlCenter(MainWindowType type)
{
	ImDrawList* dl = ImGui::GetBackgroundDrawList();
	const ImVec2 display_size(ImGui::GetIO().DisplaySize);
	const bool is_capturing = GSCapture::IsCapturing();
	const bool can_start_capture = GSConfig.EnableVideoCapture || GSConfig.EnableAudioCapture;
	const bool can_load_state = s_current_disc_crc != 0 && !Achievements::IsHardcoreModeActive();
	const bool can_save_state = s_current_disc_crc != 0;

	dl->AddRectFilledMultiColor(
		ImVec2(0.0f, 0.0f), display_size,
		IM_COL32(4, 8, 18, 130), IM_COL32(4, 8, 18, 130),
		IM_COL32(4, 8, 20, 235), IM_COL32(4, 8, 20, 235));

	char time_buf[64] = {};
	const std::time_t now_t = std::time(nullptr);
	std::tm tm_local = {};
#ifdef _MSC_VER
	localtime_s(&tm_local, &now_t);
#else
	localtime_r(&now_t, &tm_local);
#endif
	std::strftime(time_buf, sizeof(time_buf), "%H:%M", &tm_local);
	const ImVec2 time_sz = g_large_font.first->CalcTextSizeA(g_large_font.second, FLT_MAX, 0.0f, time_buf);
	ImGuiFullscreen::AddTextWithShadow(dl, g_large_font,
		ImVec2(display_size.x - LayoutScale(40.0f) - time_sz.x, LayoutScale(24.0f)), IM_COL32(255, 255, 255, 245), time_buf);

	// Activity Card (Current Game Status) floating above the bottom dock
	const float dock_h = LayoutScale(84.0f);
	const float dock_y = display_size.y - dock_h - LayoutScale(LAYOUT_FOOTER_HEIGHT) - LayoutScale(18.0f);
	const float card_w = LayoutScale(460.0f);
	const float card_h = LayoutScale(132.0f);
	const ImVec2 card_pos(LayoutScale(48.0f), dock_y - card_h - LayoutScale(26.0f));
	const ImVec2 card_max(card_pos.x + card_w, card_pos.y + card_h);

	dl->AddRectFilled(card_pos, card_max, IM_COL32(14, 24, 46, 225), LayoutScale(18.0f));
	dl->AddRect(card_pos, card_max, IM_COL32(255, 255, 255, 45), LayoutScale(18.0f), LayoutScale(1.2f));

	const ImVec2 cov_min = card_pos + LayoutScale(14.0f, 14.0f);
	const ImVec2 cov_max = cov_min + LayoutScale(72.0f, 104.0f);
	{
		auto lock = GameList::GetLock();
		if (const GameList::Entry* entry = GameList::GetEntryForPath(s_current_disc_path.c_str()))
			DrawGameCover(entry, dl, cov_min, cov_max);
		else
			DrawFallbackCover(dl, cov_min, cov_max);
	}

	const ImVec2 info_x(cov_max.x + LayoutScale(16.0f), card_pos.y + LayoutScale(18.0f));
	ImGuiFullscreen::AddTextWithShadow(dl, g_medium_font, info_x, GetPS5AccentColor(255), "EM EXECUCAO • CENTRO DE CONTROLE PS5");
	ImGuiFullscreen::AddTextWithShadow(dl, g_large_font, info_x + LayoutScale(0.0f, 22.0f), IM_COL32(255, 255, 255, 255), s_current_game_title.c_str());
	ImGuiFullscreen::AddTextWithShadow(dl, g_medium_font, info_x + LayoutScale(0.0f, 54.0f), IM_COL32(180, 200, 230, 230), s_current_game_subtitle.c_str());
	if (!s_current_disc_serial.empty())
	{
		const std::time_t session_time = static_cast<std::time_t>(VMManager::GetSessionPlayedTime());
		SmallString sess;
		sess.format("Sessao: {}", GameList::FormatTimespan(session_time, true));
		ImGuiFullscreen::AddTextWithShadow(dl, g_medium_font, info_x + LayoutScale(0.0f, 78.0f), IM_COL32(160, 185, 220, 220), sess.c_str());
	}

	// Submenu floating glass panel
	if (s_current_pause_submenu != PauseSubMenu::None)
	{
		const ImVec2 sub_sz(LayoutScale(420.0f), LayoutScale(260.0f));
		const ImVec2 sub_pos((display_size.x - sub_sz.x) * 0.5f, dock_y - sub_sz.y - LayoutScale(24.0f));
		if (BeginFullscreenWindow(sub_pos, sub_sz, "ps5_cc_submenu", HEX_TO_IMVEC4(0x0c1528, 0xee), LayoutScale(18.0f), ImVec2(14.0f, 14.0f)))
		{
			ResetFocusHere();
			BeginMenuButtons(4, 0.0f, LAYOUT_MENU_BUTTON_X_PADDING, LAYOUT_MENU_BUTTON_Y_PADDING, LAYOUT_MENU_BUTTON_HEIGHT_NO_SUMMARY);

			if (WantsToCloseMenu())
				OpenPauseSubMenu(PauseSubMenu::None);

			switch (s_current_pause_submenu)
			{
				case PauseSubMenu::Emulation:
					if (ActiveButton(ICON_FA_FORWARD_FAST "  Alternar Limite de FPS", false))
					{
						DoToggleFrameLimit();
						ClosePauseMenu();
					}
					if (ActiveButton(ICON_FA_MICROCHIP "  Alternar Software/Hardware", false))
					{
						DoToggleSoftwareRenderer();
						ClosePauseMenu();
					}
					if (ActiveButton(ICON_FA_COMPACT_DISC "  Trocar Disco", false))
						RequestChangeDisc();
					if (ActiveButton(ICON_FA_ARROWS_SPIN "  Reiniciar Console", false))
						RequestReset();
					break;

				case PauseSubMenu::Capture:
					if (ActiveButton(ICON_FA_CAMERA "  Capturar Screenshot", false))
					{
						GSQueueSnapshot(std::string());
						ClosePauseMenu();
					}
					if (ActiveButton(is_capturing ? ICON_FA_VIDEO_SLASH "  Parar Gravacao" : ICON_FA_VIDEO "  Gravar Video",
							false, is_capturing || can_start_capture))
					{
						GSToggleVideoCapture();
						ClosePauseMenu();
					}
					break;

				case PauseSubMenu::Settings:
					if (ActiveButton(ICON_FA_WRENCH "  Configuracoes deste Jogo", false, !s_current_disc_serial.empty()))
						SwitchToGameSettings(s_current_disc_serial, s_current_disc_crc);
					if (ActiveButton(ICON_FA_SLIDERS "  Configuracoes Globais PCS5", false))
						SwitchToSettings();
					break;

				case PauseSubMenu::Exit:
					if (ActiveButton(ICON_FA_FLOPPY_DISK "  Sair e Salvar Estado", false, can_save_state))
						RequestShutdown(true);
					if (ActiveButton(ICON_FA_POWER_OFF "  Sair sem Salvar", false))
						RequestShutdown(false);
					if (ActiveButton(ICON_FA_ARROWS_SPIN "  Reiniciar Console", false))
						RequestReset();
					break;

				case PauseSubMenu::Achievements:
					if (ActiveButton(ICON_FA_TROPHY "  Trofeus (Conquistas)", false))
						OpenAchievementsWindow();
					if (ActiveButton(ICON_FA_STOPWATCH "  Classificacoes", false))
						OpenLeaderboardsWindow();
					break;

				default:
					break;
			}

			EndMenuButtons();
		}
		EndFullscreenWindow();
	}

	// Bottom Floating PS5 Control Center Dock
	const float dock_w = std::min(display_size.x - LayoutScale(80.0f), LayoutScale(760.0f));
	const ImVec2 dock_pos((display_size.x - dock_w) * 0.5f, dock_y);

	if (BeginFullscreenWindow(dock_pos, ImVec2(dock_w, dock_h), "ps5_control_center_dock",
			HEX_TO_IMVEC4(0x0c1528, 0xe8), dock_h * 0.5f, ImVec2(18.0f, 10.0f)))
	{
		if (s_current_pause_submenu == PauseSubMenu::None)
			ResetFocusHere();

		if (s_current_pause_submenu == PauseSubMenu::None && WantsToCloseMenu())
			ClosePauseMenu();

		ImDrawList* ddl = ImGui::GetWindowDrawList();
		ddl->AddRect(dock_pos, dock_pos + ImVec2(dock_w, dock_h), IM_COL32(255, 255, 255, 50), dock_h * 0.5f, LayoutScale(1.2f));

		struct DockItem
		{
			const char* id;
			const char* icon;
			const char* label;
			bool enabled;
			bool active;
			std::function<void()> on_click;
		};

		const std::array<DockItem, 8> items = {{
			{"##cc_resume", ICON_FA_PLAY, "Retomar", true, false, []() { ClosePauseMenu(); }},
			{"##cc_load", ICON_FA_ARROW_ROTATE_LEFT, "Carregar", can_load_state, false, []() {
				if (OpenSaveStateSelector(true))
					s_current_main_window = MainWindowType::None;
			}},
			{"##cc_save", ICON_FA_DOWNLOAD, "Salvar", can_save_state, false, []() {
				if (OpenSaveStateSelector(false))
					s_current_main_window = MainWindowType::None;
			}},
			{"##cc_cheevo", ICON_FA_TROPHY, "Trofeus", Achievements::HasAchievementsOrLeaderboards(),
				s_current_pause_submenu == PauseSubMenu::Achievements, []() {
					if (!Achievements::HasLeaderboards())
						OpenAchievementsWindow();
					else
						OpenPauseSubMenu(s_current_pause_submenu == PauseSubMenu::Achievements ? PauseSubMenu::None : PauseSubMenu::Achievements);
			}},
			{"##cc_cap", ICON_FA_CAMERA, "Captura", true, s_current_pause_submenu == PauseSubMenu::Capture, []() {
				OpenPauseSubMenu(s_current_pause_submenu == PauseSubMenu::Capture ? PauseSubMenu::None : PauseSubMenu::Capture);
			}},
			{"##cc_emu", ICON_FA_MICROCHIP, "Sistema", true, s_current_pause_submenu == PauseSubMenu::Emulation, []() {
				OpenPauseSubMenu(s_current_pause_submenu == PauseSubMenu::Emulation ? PauseSubMenu::None : PauseSubMenu::Emulation);
			}},
			{"##cc_cfg", ICON_FA_SLIDERS, "Ajustes", true, s_current_pause_submenu == PauseSubMenu::Settings, []() {
				OpenPauseSubMenu(s_current_pause_submenu == PauseSubMenu::Settings ? PauseSubMenu::None : PauseSubMenu::Settings);
			}},
			{"##cc_pwr", ICON_FA_POWER_OFF, "Energia", true, s_current_pause_submenu == PauseSubMenu::Exit, [can_save_state]() {
				if (!can_save_state)
					RequestShutdown(false);
				else
					OpenPauseSubMenu(s_current_pause_submenu == PauseSubMenu::Exit ? PauseSubMenu::None : PauseSubMenu::Exit);
			}},
		}};

		const float slot_w = (dock_w - LayoutScale(36.0f)) / static_cast<float>(items.size());
		const float btn_r = LayoutScale(24.0f);

		for (size_t i = 0; i < items.size(); i++)
		{
			const float cx = dock_pos.x + LayoutScale(18.0f) + slot_w * (static_cast<float>(i) + 0.5f);
			const float cy = dock_pos.y + LayoutScale(34.0f);
			const ImVec2 btn_min(cx - btn_r, cy - btn_r);
			ImGui::SetCursorScreenPos(btn_min);

			ImGui::BeginDisabled(!items[i].enabled);
			if (ImGui::InvisibleButton(items[i].id, ImVec2(btn_r * 2.0f, btn_r * 2.0f)))
				items[i].on_click();
			const bool hov = ImGui::IsItemHovered() || ImGui::IsItemFocused();
			ImGui::EndDisabled();

			const ImU32 bg = !items[i].enabled
				? IM_COL32(255, 255, 255, 12)
				: (hov || items[i].active ? IM_COL32(255, 255, 255, 240) : IM_COL32(255, 255, 255, 28));
			const ImU32 fg = !items[i].enabled
				? IM_COL32(120, 130, 150, 140)
				: (hov || items[i].active ? IM_COL32(8, 14, 28, 255) : IM_COL32(240, 246, 255, 240));

			ddl->AddCircleFilled(ImVec2(cx, cy), btn_r, bg, 28);
			if (hov)
				ddl->AddCircle(ImVec2(cx, cy), btn_r + LayoutScale(3.5f), GetPS5AccentColor(235), 28, LayoutScale(2.0f));

			const ImVec2 icon_sz = g_medium_font.first->CalcTextSizeA(g_medium_font.second, FLT_MAX, 0.0f, items[i].icon);
			ddl->AddText(g_medium_font.first, g_medium_font.second,
				ImVec2(cx - icon_sz.x * 0.5f, cy - icon_sz.y * 0.5f), fg, items[i].icon);

			if (hov || items[i].active)
			{
				const ImVec2 lbl_sz = g_medium_font.first->CalcTextSizeA(g_medium_font.second * 0.85f, FLT_MAX, 0.0f, items[i].label);
				ddl->AddText(g_medium_font.first, g_medium_font.second * 0.85f,
					ImVec2(cx - lbl_sz.x * 0.5f, cy + btn_r + LayoutScale(4.0f)), IM_COL32(240, 248, 255, 245), items[i].label);
			}
		}
	}
	EndFullscreenWindow();

	SetStandardSelectionFooterText(true);
}

void FullscreenUI::DrawGameGrid(const ImVec2& heading_size)
{
	ImGuiIO& io = ImGui::GetIO();
	if (!BeginFullscreenWindow(
			ImVec2(0.0f, heading_size.y),
			ImVec2(io.DisplaySize.x, io.DisplaySize.y - heading_size.y - LayoutScale(LAYOUT_FOOTER_HEIGHT)), "game_grid",
			UIBackgroundColor))
	{
		EndFullscreenWindow();
		return;
	}

	if (!AreAnyDialogsOpen() && WantsToCloseMenu())
		SwitchToLanding();

	ResetFocusHere();
	BeginMenuButtons();

	const ImGuiStyle& style = ImGui::GetStyle();

	const float title_spacing = LayoutScale(10.0f);
	const float item_spacing = LayoutScale(20.0f);
	const float item_width_with_spacing = std::floor(LayoutScale(LAYOUT_SCREEN_WIDTH / 5.0f));
	const float item_width = item_width_with_spacing - item_spacing;
	const float image_width = item_width - (style.FramePadding.x * 2.0f);
	const float image_height = image_width * 1.33f;
	const ImVec2 image_size(image_width, image_height);
	const float item_height = (style.FramePadding.y * 2.0f) + image_height + title_spacing + GetLineHeight(g_medium_font);
	const ImVec2 item_size(item_width, item_height);
	const u32 grid_count_x = std::floor(ImGui::GetWindowWidth() / item_width_with_spacing);
	const float start_x =
		(static_cast<float>(ImGui::GetWindowWidth()) - (item_width_with_spacing * static_cast<float>(grid_count_x))) * 0.5f;

	SmallString draw_title;

	u32 grid_x = 0;
	for (const GameList::Entry* entry : s_game_list_sorted_entries)
	{
		ImGuiWindow* window = ImGui::GetCurrentWindow();
		if (window->SkipItems)
			continue;

		if (grid_x == grid_count_x)
		{
			grid_x = 0;
			ImGui::SetCursorPosX(start_x);
			ImGui::SetCursorPosY(ImGui::GetCursorPosY() + item_spacing);
		}
		else
		{
			ImGui::SameLine(start_x + static_cast<float>(grid_x) * (item_width + item_spacing));
		}

		const ImGuiID id = window->GetID(entry->path.c_str(), entry->path.c_str() + entry->path.length());
		const ImVec2 pos(window->DC.CursorPos);
		ImRect bb(pos, pos + item_size);
		ImGui::ItemSize(item_size);
		if (ImGui::ItemAdd(bb, id))
		{
			bool held;
			bool hovered;
			bool pressed = ImGui::ButtonBehavior(bb, id, &hovered, &held, 0);
			if (hovered)
			{
				const ImU32 col = ImGui::GetColorU32(held ? ImGuiCol_ButtonActive : ImGuiCol_ButtonHovered, 0.7f);

				const float t = std::min<float>(std::abs(std::sin(ImGui::GetTime() * 0.75) * 1.1), 1.0f);
				ImGui::PushStyleColor(ImGuiCol_Border, ImGui::GetColorU32(ImGuiCol_Border, t));

				ImGuiFullscreen::DrawMenuButtonFrame(bb.Min, bb.Max, col, true, LayoutScale(ImGuiFullscreen::LAYOUT_FRAME_ROUNDING));

				ImGui::PopStyleColor();
			}

			bb.Min += style.FramePadding;
			bb.Max -= style.FramePadding;

			DrawGameCover(entry, ImGui::GetWindowDrawList(), bb.Min, bb.Min + image_size);
			if (s_show_favorite_icons && entry->is_favorite)
			{
				const float star_size = std::clamp(image_width * 0.12f, LayoutScale(18.0f), LayoutScale(42.0f));
				const ImVec2 star_pos(bb.Min.x + image_width - star_size - LayoutScale(10.0f), bb.Min.y + LayoutScale(6.0f));
				ImGui::GetWindowDrawList()->AddText(g_medium_font.first, star_size,
					ImVec2(star_pos.x + LayoutScale(3.0f), star_pos.y + LayoutScale(3.0f)),
					IM_COL32(0, 0, 0, 200), ICON_PF_STAR);
				ImGui::GetWindowDrawList()->AddText(g_medium_font.first, star_size, star_pos,
					IM_COL32(255, 196, 0, 255), ICON_PF_STAR);
			}
			if (s_show_custom_settings_icons && entry->has_custom_settings)
			{
				const float gear_size = std::clamp(image_width * 0.12f, LayoutScale(18.0f), LayoutScale(42.0f));
				const ImVec2 gear_pos(bb.Min.x + LayoutScale(6.0f), bb.Min.y + LayoutScale(6.0f));
				ImGui::GetWindowDrawList()->AddText(g_medium_font.first, gear_size,
					ImVec2(gear_pos.x + LayoutScale(3.0f), gear_pos.y + LayoutScale(3.0f)),
					IM_COL32(0, 0, 0, 200), ICON_FA_GEAR);
				ImGui::GetWindowDrawList()->AddText(g_medium_font.first, gear_size, gear_pos,
					IM_COL32(87, 181, 255, 255), ICON_FA_GEAR);
			}

			const bool show_titles = Host::GetBaseBoolSettingValue("UI", "FullscreenUIShowGameGridTitles", true);

			if (show_titles)
			{
				const ImRect title_bb(ImVec2(bb.Min.x, bb.Min.y + image_height + title_spacing), bb.Max);
				const std::string_view full_title(entry->GetTitle(s_prefer_english_titles));
				const std::string_view title = TrimString(g_medium_font, full_title, title_bb.GetWidth());
				draw_title.clear();
				fmt::format_to(std::back_inserter(draw_title), "{}{}", title, (title.length() == full_title.length()) ? "" : g_ellipsis);
				ImGui::PushFont(g_medium_font.first, g_medium_font.second);
				ImGuiFullscreen::RenderTextClippedWithShadow(
					title_bb.Min, title_bb.Max, draw_title.c_str(), draw_title.c_str() + draw_title.length(), nullptr, ImVec2(0.5f, 0.0f), &title_bb);
				ImGui::PopFont();
			}

			if (pressed)
			{
				HandleGameListActivate(entry);
			}
			else if (hovered && (ImGui::IsItemClicked(ImGuiMouseButton_Right) || ImGui::Shortcut(ImGuiKey_NavGamepadMenu) ||
									ImGui::Shortcut(ImGuiKey_F3)))
			{
				HandleGameListOptions(entry);
			}
		}

		grid_x++;
	}

	EndMenuButtons();
	EndFullscreenWindow();
}

void FullscreenUI::HandleGameListActivate(const GameList::Entry* entry)
{
	// launch game
	if (!OpenLoadStateSelectorForGameResume(entry))
		DoStartPath(entry->path);
}

void FullscreenUI::HandleGameListOptions(const GameList::Entry* entry)
{
	const bool is_favorite = entry->is_favorite;
	ImGuiFullscreen::ChoiceDialogOptions options = {
		{FSUI_ICONSTR(ICON_FA_WRENCH, "Game Properties"), false},
		{is_favorite ? FSUI_ICONSTR(ICON_PF_STAR, "Remove from Favorites") : FSUI_ICONSTR(ICON_PF_STAR, "Add to Favorites"), false},
		{FSUI_ICONSTR(ICON_FA_PLAY, "Resume Game"), false},
		{FSUI_ICONSTR(ICON_FA_ARROW_ROTATE_LEFT, "Load State"), false},
		{FSUI_ICONSTR(ICON_PF_START, "Default Boot"), false},
		{FSUI_ICONSTR(ICON_FA_FORWARD_FAST, "Fast Boot"), false},
		{FSUI_ICONSTR(ICON_FA_COMPACT_DISC, "Full Boot"), false},
	};

	const time_t entry_played_time = GameList::GetCachedPlayedTimeForSerial(entry->serial);
	if (entry_played_time)
		options.emplace_back(FSUI_ICONSTR(ICON_FA_STOPWATCH, "Reset Play Time"), false);
	options.emplace_back(FSUI_ICONSTR(ICON_FA_SQUARE_XMARK, "Close Menu"), false);

	const bool has_resume_state = VMManager::HasSaveStateInSlot(entry->serial.c_str(), entry->crc, -1);
	OpenChoiceDialog(entry->GetTitle(s_prefer_english_titles).c_str(), false, std::move(options),
		[has_resume_state, entry_path = entry->path, entry_serial = entry->serial, entry_title = entry->title, entry_played_time,
			is_favorite](s32 index, const std::string& title, bool checked) {
			switch (index)
			{
				case 0: // Open Game Properties
					SwitchToGameSettings(entry_path);
					break;
				case 1: // Add/Remove from Favorites
					GameList::SaveFavoriteForPath(entry_path, !is_favorite);
					s_game_list_needs_sort = true;
					break;
				case 2: // Resume Game
					DoStartPath(entry_path, has_resume_state ? std::optional<s32>(-1) : std::optional<s32>());
					break;
				case 3: // Load State
					OpenLoadStateSelectorForGame(entry_path);
					break;
				case 4: // Default Boot
					DoStartPath(entry_path);
					break;
				case 5: // Fast Boot
					DoStartPath(entry_path, std::nullopt, true);
					break;
				case 6: // Full Boot
					DoStartPath(entry_path, std::nullopt, false);
					break;
				case 7:
					{
						// Close Menu
						if (!entry_played_time)
							break;

						// Reset Play Time
						OpenConfirmMessageDialog(FSUI_ICONSTR(ICON_FA_STOPWATCH, "Confirm Reset"),
							fmt::format(FSUI_FSTR("Are you sure you want to reset the play time for '{}' ({})?\n\n"
												  "Your current play time is {}.\n\nThis action cannot be undone."),
											entry_title.empty() ? FSUI_STR("empty title") : entry_title,
											entry_serial.empty() ? FSUI_STR("no serial") : entry_serial,
											GameList::FormatTimespan(entry_played_time, true)),
							[entry_serial](bool result) {
								if (result)
									GameList::ClearPlayedTimeForSerial(entry_serial);
							}, false);
					}
					break;
				default: // Close Menu
					break;
			}

			CloseChoiceDialog();
		});
}

void FullscreenUI::DrawGameListSettingsWindow()
{
	ImGuiIO& io = ImGui::GetIO();
	const ImVec2 heading_size =
		ImVec2(io.DisplaySize.x, GetLineHeight(g_large_font) +
									 (LayoutScale(LAYOUT_MENU_BUTTON_Y_PADDING) * 2.0f) + LayoutScale(2.0f));

	const float bg_alpha = VMManager::HasValidVM() ? 0.90f : 1.0f;

	if (BeginFullscreenWindow(ImVec2(0.0f, 0.0f), heading_size, "gamelist_view", MulAlpha(UIPrimaryColor, bg_alpha)))
	{
		BeginNavBar();

		if (NavButton(ICON_PF_BACKWARD, true, true))
		{
			s_current_main_window = MainWindowType::GameList;
			s_game_list_needs_sort = true;
			QueueResetFocus(FocusResetType::WindowChanged);
		}

		NavTitle(FSUI_CSTR("Game List Settings"));
		EndNavBar();
	}

	EndFullscreenWindow();

	if (!BeginFullscreenWindow(
			ImVec2(0.0f, heading_size.y),
			ImVec2(io.DisplaySize.x, io.DisplaySize.y - heading_size.y - LayoutScale(LAYOUT_FOOTER_HEIGHT)),
			"settings_parent", UIBackgroundColor, 0.0f, ImVec2(ImGuiFullscreen::LAYOUT_MENU_WINDOW_X_PADDING, 0.0f)))
	{
		EndFullscreenWindow();
		return;
	}

	if (ImGui::IsWindowFocused() && WantsToCloseMenu())
	{
		s_current_main_window = MainWindowType::GameList;
		s_game_list_needs_sort = true;
		QueueResetFocus(FocusResetType::WindowChanged);
	}

	auto lock = Host::GetSettingsLock();
	SettingsInterface* bsi = GetEditingSettingsInterface(false);

	BeginMenuButtons();

	MenuHeading(FSUI_CSTR("Search Directories"));
	if (MenuButton(FSUI_ICONSTR(ICON_FA_FOLDER_PLUS, "Add Search Directory"), FSUI_CSTR("Adds a new directory to the game search list.")))
	{
		OpenFileSelector(FSUI_ICONSTR(ICON_FA_FOLDER_PLUS, "Add Search Directory"), true, [](const std::string& dir) {
			if (!dir.empty())
			{
				auto lock = Host::GetSettingsLock();
				SettingsInterface* bsi = Host::Internal::GetBaseSettingsLayer();

				bsi->AddToStringList("GameList", "RecursivePaths", dir.c_str());
				bsi->RemoveFromStringList("GameList", "Paths", dir.c_str());
				SetSettingsChanged(bsi);
				PopulateGameListDirectoryCache(bsi);
				Host::RefreshGameListAsync(false);
			}

			CloseFileSelector();
		});
	}

	for (const auto& it : s_game_list_directories_cache)
	{
		if (MenuButton(it.first.c_str(), it.second ? FSUI_CSTR("Scanning Subdirectories") : FSUI_CSTR("Not Scanning Subdirectories")))
		{
			ImGuiFullscreen::ChoiceDialogOptions options = {
				{FSUI_ICONSTR(ICON_FA_FOLDER_OPEN, "Open in File Browser"), false},
				{it.second ? (FSUI_ICONSTR(ICON_FA_FOLDER_MINUS, "Disable Subdirectory Scanning")) :
							 (FSUI_ICONSTR(ICON_FA_FOLDER_PLUS, "Enable Subdirectory Scanning")),
					false},
				{FSUI_ICONSTR(ICON_FA_TRASH, "Remove From List"), false},
				{FSUI_ICONSTR(ICON_FA_SQUARE_XMARK, "Close Menu"), false},
			};

			OpenChoiceDialog(SmallString::from_format(ICON_FA_FOLDER " {}", it.first).c_str(), false, std::move(options),
				[dir = it.first, recursive = it.second](s32 index, const std::string& title, bool checked) {
					if (index < 0)
						return;

					if (index == 0)
					{
						// Open In File Browser.
						ExitFullscreenAndOpenURL(Path::CreateFileURL(dir));
					}
					else if (index == 1)
					{
						// Toggle Subdirectory Scanning.
						{
							auto lock = Host::GetSettingsLock();
							SettingsInterface* bsi = Host::Internal::GetBaseSettingsLayer();
							if (!recursive)
							{
								bsi->RemoveFromStringList("GameList", "Paths", dir.c_str());
								bsi->AddToStringList("GameList", "RecursivePaths", dir.c_str());
							}
							else
							{
								bsi->RemoveFromStringList("GameList", "RecursivePaths", dir.c_str());
								bsi->AddToStringList("GameList", "Paths", dir.c_str());
							}

							SetSettingsChanged(bsi);
							PopulateGameListDirectoryCache(bsi);
						}

						Host::RefreshGameListAsync(false);
					}
					else if (index == 2)
					{
						// Remove From List.
						auto lock = Host::GetSettingsLock();
						SettingsInterface* bsi = Host::Internal::GetBaseSettingsLayer();
						bsi->RemoveFromStringList("GameList", "Paths", dir.c_str());
						bsi->RemoveFromStringList("GameList", "RecursivePaths", dir.c_str());
						SetSettingsChanged(bsi);
						PopulateGameListDirectoryCache(bsi);
						Host::RefreshGameListAsync(false);
					}

					CloseChoiceDialog();
				});
		}
	}

	static constexpr const char* view_types[] = {
		FSUI_NSTR("Game Grid"),
		FSUI_NSTR("Game List"),
	};
	static constexpr const char* sort_types[] = {
		FSUI_NSTR("Type"),
		FSUI_NSTR("Serial"),
		FSUI_NSTR("Title"),
		FSUI_NSTR("File Title"),
		FSUI_NSTR("CRC"),
		FSUI_NSTR("Time Played"),
		FSUI_NSTR("Last Played"),
		FSUI_NSTR("Size"),
	};

	MenuHeading(FSUI_CSTR("List Settings"));
	{
		DrawIntListSetting(bsi, FSUI_ICONSTR(ICON_FA_BORDER_ALL, "Default View"), FSUI_CSTR("Sets which view the game list will open to."),
			"UI", "DefaultFullscreenUIGameView", 0, view_types, std::size(view_types), true);
		DrawIntListSetting(bsi, FSUI_ICONSTR(ICON_FA_SORT, "Sort By"), FSUI_CSTR("Determines which field the game list will be sorted by."),
			"UI", "FullscreenUIGameSort", 0, sort_types, std::size(sort_types), true);
		DrawToggleSetting(bsi, FSUI_ICONSTR(ICON_FA_ARROW_DOWN_A_Z, "Sort Reversed"),
			FSUI_CSTR("Reverses the game list sort order from the default (usually ascending to descending)."), "UI",
			"FullscreenUIGameSortReverse", false);
		DrawToggleSetting(bsi, FSUI_ICONSTR(ICON_FA_TAG, "Show Titles"),
			FSUI_CSTR("Shows Titles for Games when in Game Grid View Mode"), "UI",
			"FullscreenUIShowGameGridTitles", true);
		DrawToggleSetting(bsi, FSUI_ICONSTR(ICON_PF_STAR, "Favorites Only"),
			FSUI_CSTR("Only displays games marked as favorites in the list and grid."), "UI",
			"FullscreenUIFavoritesOnly", false);
		DrawToggleSetting(bsi, FSUI_ICONSTR(ICON_PF_STAR, "Show Favorite Icons"),
			FSUI_CSTR("Shows a star icon in the game list on favorited games."), "UI",
			"ShowFavoriteIcons", true);
		DrawToggleSetting(bsi, FSUI_ICONSTR(ICON_FA_GEAR, "Show Custom Settings Icons"),
			FSUI_CSTR("Shows a gear icon in the game list on games with custom settings applied."), "UI",
			"ShowCustomSettingsIcons", true);
	}

	MenuHeading(FSUI_CSTR("Operations"));
	{
		if (MenuButton(
				FSUI_ICONSTR(ICON_FA_MAGNIFYING_GLASS, "Scan For New Games"), FSUI_CSTR("Identifies any new files added to the game directories.")))
		{
			Host::RefreshGameListAsync(false);
		}
		if (MenuButton(FSUI_ICONSTR(ICON_FA_ARROW_ROTATE_RIGHT, "Rescan All Games"),
				FSUI_CSTR("Forces a full rescan of all games previously identified.")))
		{
			Host::RefreshGameListAsync(true);
		}
	}

	EndMenuButtons();

	EndFullscreenWindow();

	SetStandardSelectionFooterText(true);
}

void FullscreenUI::SwitchToGameList()
{
	s_current_main_window = MainWindowType::GameList;
	s_game_list_needs_sort = true;
	s_game_list_view = static_cast<GameListView>(Host::GetBaseIntSettingValue("UI", "DefaultFullscreenUIGameView", 0));
	{
		auto lock = Host::GetSettingsLock();
		PopulateGameListDirectoryCache(Host::Internal::GetBaseSettingsLayer());
	}
	QueueResetFocus(FocusResetType::WindowChanged);
}

GSTexture* FullscreenUI::GetGameListCover(const GameList::Entry* entry)
{
	// lookup and grab cover image
	auto cover_it = s_cover_image_map.find(entry->path);
	if (cover_it == s_cover_image_map.end())
	{
		std::string cover_path(GameList::GetCoverImagePathForEntry(entry));
		cover_it = s_cover_image_map.emplace(entry->path, std::move(cover_path)).first;
	}

	GSTexture* const cover_texture = (!cover_it->second.empty()) ? GetCachedTextureAsync(cover_it->second.c_str()) : nullptr;
	return (cover_texture != GetPlaceholderTexture().get()) ? cover_texture : nullptr;
}

GSTexture* FullscreenUI::GetTextureForGameListEntryType(GameList::EntryType type, const ImVec2& size, SvgScaling mode)
{
	switch (type)
	{
		case GameList::EntryType::ELF:
			return GetCachedSvgTexture("fullscreenui/applications-system.svg", size, mode);

		case GameList::EntryType::PS1Disc:
		case GameList::EntryType::PS2Disc:
		default:
			return GetCachedSvgTexture("fullscreenui/media-cdrom.svg", size, mode);
	}
}

void FullscreenUI::DrawGameCover(const GameList::Entry* entry, const ImVec2& size)
{
	// Used in DrawGameList (selected preview)
	const GSTexture* cover_texture = GetGameListCover(entry);

	pxAssert(ImGui::GetCurrentContext()->Style.ImageBorderSize == 0);
	const ImVec2 origin = ImGui::GetCursorPos();

	if (cover_texture)
	{
		const ImRect image_rect(CenterImage(size,
			ImVec2(static_cast<float>(cover_texture->GetWidth()), static_cast<float>(cover_texture->GetHeight()))));

		ImGui::SetCursorPos(origin + image_rect.Min);
		ImGui::Image(reinterpret_cast<ImTextureID>(cover_texture->GetNativeHandle()), image_rect.GetSize());
	}
	else
	{
		const float min_size = std::min(size.x, size.y);
		const ImVec2 image_square(min_size, min_size);
		GSTexture* const icon_texture = GetTextureForGameListEntryType(entry->type, image_square);

		const ImRect image_rect(CenterImage(size, image_square));

		ImGui::SetCursorPos(origin + image_rect.Min);
		DrawSvgTexture(icon_texture, image_square, UIBackgroundTextColor);
	}
	// Pretend the image we drew was the the size passed to us
	ImGui::SetCursorPos(origin);
	ImGui::Dummy(size);
}

void FullscreenUI::DrawGameCover(const GameList::Entry* entry, ImDrawList* draw_list, const ImVec2& min, const ImVec2& max)
{
	// Used in DrawPauseMenu, DrawGameList (list item), DrawGameGrid
	const GSTexture* cover_texture = GetGameListCover(entry);

	if (cover_texture)
	{
		const ImRect image_rect(CenterImage(ImRect(min, max),
			ImVec2(static_cast<float>(cover_texture->GetWidth()), static_cast<float>(cover_texture->GetHeight()))));

		draw_list->AddImage(reinterpret_cast<ImTextureID>(cover_texture->GetNativeHandle()),
			image_rect.Min, image_rect.Max);
	}
	else
	{
		const float min_size = std::min(max.x - min.x, max.y - min.y);
		const ImVec2 image_square(min_size, min_size);

		const ImRect image_rect(CenterImage(ImRect(min, max), image_square));

		DrawListSvgTexture(draw_list, GetTextureForGameListEntryType(entry->type, image_square, SvgScaling::Fit),
			image_rect.Min, image_rect.Max, ImGui::GetColorU32(UIBackgroundTextColor));
	}
}

void FullscreenUI::DrawFallbackCover(const ImVec2& size)
{
	pxAssert(ImGui::GetCurrentContext()->Style.ImageBorderSize == 0);
	const ImVec2 origin = ImGui::GetCursorPos();

	const float min_size = std::min(size.x, size.y);
	const ImVec2 image_square(min_size, min_size);
	GSTexture* const icon_texture = GetTextureForGameListEntryType(GameList::EntryType::PS2Disc, image_square);

	const ImRect image_rect(CenterImage(size, image_square));

	ImGui::SetCursorPos(origin + image_rect.Min);
	DrawSvgTexture(icon_texture, image_square, UIBackgroundTextColor);

	// Pretend the image we drew was the the size passed to us
	ImGui::SetCursorPos(origin);
	ImGui::Dummy(size);
}

void FullscreenUI::DrawFallbackCover(ImDrawList* draw_list, const ImVec2& min, const ImVec2& max)
{
	const float min_size = std::min(max.x - min.x, max.y - min.y);
	const ImVec2 image_square(min_size, min_size);

	const ImRect image_rect(CenterImage(ImRect(min, max), image_square));

	DrawListSvgTexture(draw_list, GetTextureForGameListEntryType(GameList::EntryType::PS2Disc, image_square, SvgScaling::Fit),
		image_rect.Min, image_rect.Max, ImGui::GetColorU32(UIBackgroundTextColor));
}

//////////////////////////////////////////////////////////////////////////
// Overlays
//////////////////////////////////////////////////////////////////////////

void FullscreenUI::ExitFullscreenAndOpenURL(const std::string_view url)
{
	Host::RunOnCPUThread([url = std::string(url)]() {
		if (Host::IsFullscreen())
			Host::SetFullscreen(false);

		Host::OpenURL(url);
	});
}

void FullscreenUI::CopyTextToClipboard(std::string title, const std::string_view text)
{
	if (Host::CopyTextToClipboard(text))
		ShowToast(ICON_FA_CLIPBOARD, std::move(title));
	else
		ShowToast(ICON_FA_TRIANGLE_EXCLAMATION, FSUI_STR("Failed to copy text to clipboard."));
}

void FullscreenUI::OpenAboutWindow()
{
	s_about_window_open = true;
}

void FullscreenUI::DrawAboutWindow()
{
	ImGui::SetNextWindowSize(LayoutScale(1000.0f, 600.0f));
	ImGui::SetNextWindowPos(ImGui::GetIO().DisplaySize * 0.5f, ImGuiCond_Always, ImVec2(0.5f, 0.5f));
	ImGui::OpenPopup("Sobre o PCS5");

	ImGui::PushFont(g_large_font.first, g_large_font.second);
	ImGui::PushStyleVar(ImGuiStyleVar_WindowRounding, LayoutScale(ImGuiFullscreen::LAYOUT_WINDOW_ROUNDING));
	ImGui::PushStyleVar(ImGuiStyleVar_WindowPadding, LayoutScale(30.0f, 30.0f));

	if (ImGui::BeginPopupModal("Sobre o PCS5", &s_about_window_open, ImGuiWindowFlags_NoTitleBar | ImGuiWindowFlags_NoResize))
	{
		const ImVec2 image_size = LayoutScale(500.0f, 76.0f);
		const ImRect image_bb(ImGui::GetCursorScreenPos(), ImGui::GetCursorScreenPos() + ImVec2(ImGui::GetCurrentWindow()->WorkRect.GetWidth(), image_size.y));
		const ImRect image_rect(CenterImage(image_bb, image_size));
		const float start_y = ImGui::GetCursorPosY();

		DrawListSvgTexture(ImGui::GetWindowDrawList(), s_banner_texture.get(), image_rect.Min, image_rect.Max);

		ImGui::SetCursorPosY(start_y + image_size.y + LayoutScale(2.0f));
		static const std::string version_text = fmt::format("PCS5 — Emulador PS2 com Interface PlayStation 5 (Base: {})", BuildVersion::GitRev);
		const float version_center_x =
			ImGui::GetCursorPosX() + ((ImGui::GetCurrentWindow()->WorkRect.GetWidth() - ImGui::CalcTextSize(version_text.c_str()).x) * 0.5f);
		ImGui::SetCursorPosX(version_center_x);
		ImGui::TextUnformatted(version_text.c_str());

		const float indent = LayoutScale(12.0f);
		ImGui::SetCursorPosY(ImGui::GetCursorPosY() + indent);
		ImGui::TextWrapped("%s",
			"PCS5 e um emulador de PlayStation 2 com interface estilo console PS5 nativa renderizada direto na GPU, construido sobre o nucleo de emulacao do projeto open-source PCSX2.");
		ImGui::NewLine();

		ImGui::TextWrapped("%s",
			FSUI_CSTR("PlayStation 2 and PS2 are registered trademarks of Sony Interactive Entertainment. This application is not "
					  "affiliated in any way with Sony Interactive Entertainment."));

		BeginMenuButtons();

		if (ActiveButton(FSUI_ICONSTR(ICON_FA_GLOBE, "Website"), false))
			ExitFullscreenAndOpenURL(PCSX2_WEBSITE_URL);

		if (ActiveButton(FSUI_ICONSTR(ICON_FA_PERSON_BOOTH, "Support Forums"), false))
			ExitFullscreenAndOpenURL(PCSX2_FORUMS_URL);

		if (ActiveButton(FSUI_ICONSTR(ICON_FA_BUG, "GitHub Repository"), false))
			ExitFullscreenAndOpenURL(PCSX2_GITHUB_URL);

		if (ActiveButton(FSUI_ICONSTR(ICON_FA_NEWSPAPER, "License"), false))
			ExitFullscreenAndOpenURL(PCSX2_LICENSE_URL);

		if (ActiveButton(FSUI_ICONSTR(ICON_FA_SQUARE_XMARK, "Close"), false) || WantsToCloseMenu())
		{
			ImGui::CloseCurrentPopup();
			s_about_window_open = false;
		}
		else
		{
			SetStandardSelectionFooterText(true);
		}

		EndMenuButtons();

		ImGui::EndPopup();
	}

	ImGui::PopStyleVar(2);
	ImGui::PopFont();
}

void FullscreenUI::OpenCoverDownloaderWindow()
{
	s_cover_downloader_open = true;
	s_cover_downloader_urls_buffer.fill('\0');
	{
		std::lock_guard<std::mutex> lock(s_cover_downloader_mutex);
		s_cover_downloader_use_title_filenames = false;
		s_cover_downloader_downloading = false;
		s_cover_downloader_has_error = false;
	}
	QueueResetFocus(FocusResetType::PopupOpened);
}

void FullscreenUI::CloseCoverDownloaderWindow()
{
	if (s_cover_downloader_thread)
	{
		{
			std::lock_guard<std::mutex> lock(s_cover_downloader_mutex);
			s_cover_downloader_downloading = false;
		}
		if (s_cover_downloader_thread->joinable())
		{
			s_cover_downloader_thread->join();
		}
		s_cover_downloader_thread.reset();
	}

	s_cover_downloader_open = false;
	s_cover_downloader_urls_buffer.fill('\0');
	{
		std::lock_guard<std::mutex> lock(s_cover_downloader_mutex);
		s_cover_downloader_use_title_filenames = false;
		s_cover_downloader_has_error = false;
	}
}

void FullscreenUI::CoverDownloaderThreadFunc(const std::vector<std::string>& urls)
{
	class CoverDownloaderProgressCallback : public ProgressCallback
	{
	public:
		CoverDownloaderProgressCallback() = default;
		~CoverDownloaderProgressCallback() = default;

		void PushState() override {}
		void PopState() override {}

		bool IsCancelled() const override
		{
			std::lock_guard<std::mutex> lock(s_cover_downloader_mutex);
			return !s_cover_downloader_downloading;
		}

		bool IsCancellable() const override
		{
			return true;
		}

		void SetCancellable(bool cancellable) override
		{
		}

		void SetTitle(const char* title) override
		{
		}

		void SetStatusText(const char* text) override
		{
			std::lock_guard<std::mutex> lock(s_cover_downloader_mutex);
			s_cover_downloader_status = text;
		}

		void SetProgressRange(u32 range) override
		{
			std::lock_guard<std::mutex> lock(s_cover_downloader_mutex);
			s_cover_downloader_progress_max = range;
			s_cover_downloader_progress_value = 0;
		}

		void SetProgressValue(u32 value) override
		{
			std::lock_guard<std::mutex> lock(s_cover_downloader_mutex);
			s_cover_downloader_progress_value = value;
		}

		void IncrementProgressValue() override
		{
			std::lock_guard<std::mutex> lock(s_cover_downloader_mutex);
			s_cover_downloader_progress_value++;
		}

		void SetProgressState(ProgressState state) override
		{
		}

		void DisplayError(const char* message) override
		{
			std::lock_guard<std::mutex> lock(s_cover_downloader_mutex);
			s_cover_downloader_status = fmt::format(FSUI_FSTR("Error: {}"), message);
			s_cover_downloader_has_error = true;
		}

		void DisplayWarning(const char* message) override
		{
			std::lock_guard<std::mutex> lock(s_cover_downloader_mutex);
			s_cover_downloader_status = fmt::format(FSUI_FSTR("Warning: {}"), message);
			s_cover_downloader_has_error = false;
		}

		void DisplayInformation(const char* message) override
		{
			std::lock_guard<std::mutex> lock(s_cover_downloader_mutex);
			s_cover_downloader_status = message;
			s_cover_downloader_has_error = false;
		}

		void DisplayDebugMessage(const char* message) override
		{
		}

		void ModalError(const char* message) override
		{
			DisplayError(message);
		}

		bool ModalConfirmation(const char* message) override
		{
			return false;
		}

		void ModalInformation(const char* message) override
		{
			DisplayInformation(message);
		}
	};

	CoverDownloaderProgressCallback callback;
	bool use_title_filenames;
	{
		std::lock_guard<std::mutex> lock(s_cover_downloader_mutex);
		use_title_filenames = s_cover_downloader_use_title_filenames;
	}
	GameList::DownloadCovers(urls, !use_title_filenames, &callback);

	{
		std::lock_guard<std::mutex> lock(s_cover_downloader_mutex);
		if (s_cover_downloader_has_error && !s_cover_downloader_status.empty())
		{
			std::string error_message = s_cover_downloader_status;
			MTGS::RunOnGSThread([error_message]() {
				ShowToast(FSUI_STR("Download Failed"), error_message, 5.0f);
			});
		}
		// We clear the cover image cache so the newly downloaded covers are picked up
		MTGS::RunOnGSThread([]() {
			s_cover_image_map.clear();
		});
		s_cover_downloader_downloading = false;
	}
}

void FullscreenUI::DrawCoverDownloaderWindow()
{
	if (!s_cover_downloader_open)
		return;

	ImGui::SetNextWindowSize(LayoutScale(700.0f, 0.0f));
	ImGui::SetNextWindowPos(
		(ImGui::GetIO().DisplaySize - LayoutScale(0.0f, ImGuiFullscreen::LAYOUT_FOOTER_HEIGHT)) * 0.5f,
		ImGuiCond_Always, ImVec2(0.5f, 0.5f));
	ImGui::OpenPopup(FSUI_ICONSTR(ICON_FA_DOWNLOAD, "Cover Downloader"));

	ImGui::PushFont(g_large_font.first, g_large_font.second);
	ImGui::PushStyleVar(ImGuiStyleVar_WindowPadding, LayoutScale(20.0f, 20.0f));
	ImGui::PushStyleVar(ImGuiStyleVar_WindowRounding, LayoutScale(10.0f));
	ImGui::PushStyleVar(ImGuiStyleVar_FramePadding,
		LayoutScale(ImGuiFullscreen::LAYOUT_MENU_BUTTON_X_PADDING, ImGuiFullscreen::LAYOUT_MENU_BUTTON_Y_PADDING));
	ImGui::PushStyleVar(ImGuiStyleVar_FrameBorderSize, 0.0f);
	ImGui::PushStyleColor(ImGuiCol_Text, UIPrimaryTextColor);
	ImGui::PushStyleColor(ImGuiCol_TitleBg, UIPrimaryDarkColor);
	ImGui::PushStyleColor(ImGuiCol_TitleBgActive, UIPrimaryColor);
	ImGui::PushStyleColor(ImGuiCol_PopupBg, UIPopupBackgroundColor);

	bool is_open = !WantsToCloseMenu();
	const u32 flags = ImGuiWindowFlags_NoCollapse | ImGuiWindowFlags_NoResize | ImGuiWindowFlags_NoMove | ImGuiWindowFlags_NoScrollbar;

	if (ImGui::BeginPopupModal(FSUI_ICONSTR(ICON_FA_DOWNLOAD, "Cover Downloader"), &is_open, flags))
	{
		ImGui::PushStyleColor(ImGuiCol_Text, UIBackgroundTextColor);
		BeginMenuButtons();
		ResetFocusHere();

		ImGui::TextWrapped("%s", FSUI_CSTR("PCSX2 can automatically download covers for games which do not currently have a cover set. We do not host any cover images, the user must provide their own source for images."));
		ImGui::SetCursorPosY(ImGui::GetCursorPosY() + LayoutScale(8.0f));
		ImGui::TextWrapped("%s", FSUI_CSTR("Enter one or more cover image URL templates below. Variables such as ${serial} and ${title} are supported. See the Qt Cover Downloader for more information."));

		ImGui::SetCursorPosY(ImGui::GetCursorPosY() + LayoutScale(10.0f));


		// URLs input section
		bool is_downloading;
		{
			std::lock_guard<std::mutex> lock(s_cover_downloader_mutex);
			is_downloading = s_cover_downloader_downloading;
		}

		{
			ImGui::TextUnformatted(FSUI_CSTR("URLs:"));
			ImGui::SetCursorPosY(ImGui::GetCursorPosY() + LayoutScale(4.0f));

			const float text_box_height = LayoutScale(55.0f);
			ImGui::SetNextItemWidth(-1.0f);

			ImGui::PushStyleVar(ImGuiStyleVar_FrameRounding, LayoutScale(8.0f));
			ImGui::PushStyleVar(ImGuiStyleVar_FramePadding, LayoutScale(12.0f, 10.0f));
			ImGui::PushStyleVar(ImGuiStyleVar_FrameBorderSize, LayoutScale(1.0f));
			ImGui::PushStyleColor(ImGuiCol_FrameBg, ImVec4(0.2f, 0.2f, 0.2f, 1.0f));
			ImGui::PushStyleColor(ImGuiCol_FrameBgHovered, ImVec4(0.25f, 0.25f, 0.25f, 1.0f));
			ImGui::PushStyleColor(ImGuiCol_FrameBgActive, ImVec4(0.3f, 0.3f, 0.3f, 1.0f));
			ImGui::PushStyleColor(ImGuiCol_Border, ImVec4(0.4f, 0.4f, 0.4f, 1.0f));
			ImGui::PushStyleColor(ImGuiCol_Text, ImVec4(1.0f, 1.0f, 1.0f, 1.0f));

			if (is_downloading)
				ImGui::BeginDisabled();
			ImGui::InputTextMultiline("##urls", s_cover_downloader_urls_buffer.data(), s_cover_downloader_urls_buffer.size(),
				ImVec2(-1.0f, text_box_height), ImGuiInputTextFlags_AllowTabInput);
			if (is_downloading)
				ImGui::EndDisabled();

			ImGui::PopStyleColor(5);
			ImGui::PopStyleVar(3);
		}

		ImGui::SetCursorPosY(ImGui::GetCursorPosY() + LayoutScale(10.0f));

		// Use Title File Names toggle
		{
			bool use_title;
			{
				std::lock_guard<std::mutex> lock(s_cover_downloader_mutex);
				use_title = s_cover_downloader_use_title_filenames;
			}

			if (ToggleButton(FSUI_ICONSTR(ICON_FA_FILE_SIGNATURE, "Use Title File Names"),
					FSUI_CSTR("Saves covers using the game's title instead of serial number."),
					&use_title, !is_downloading))
			{
				std::lock_guard<std::mutex> lock(s_cover_downloader_mutex);
				s_cover_downloader_use_title_filenames = use_title;
			}
		}

		// Progress display
		{
			std::lock_guard<std::mutex> lock(s_cover_downloader_mutex);

			if (s_cover_downloader_downloading)
			{
				ImGui::SetCursorPosY(ImGui::GetCursorPosY() + LayoutScale(10.0f));

				if (!s_cover_downloader_status.empty())
					ImGui::TextUnformatted(s_cover_downloader_status.c_str());
				else
					ImGui::TextUnformatted(FSUI_CSTR("Downloading covers..."));

				if (s_cover_downloader_progress_max > 0)
				{
					const float progress = static_cast<float>(s_cover_downloader_progress_value) /
					                       static_cast<float>(s_cover_downloader_progress_max);
					const int percent = static_cast<int>(std::round(progress * 100.0f));
					ImGui::ProgressBar(progress, ImVec2(-1.0f, LayoutScale(30.0f)), fmt::format("{}%", percent).c_str());
				}
				else
				{
					const float fraction = std::fmod(ImGui::GetTime(), 2.0f) * 0.5f;
					ImGui::ProgressBar(fraction, ImVec2(-1.0f, LayoutScale(30.0f)));
				}
			}
		}

		ImGui::SetCursorPosY(ImGui::GetCursorPosY() + LayoutScale(20.0f));

		const bool has_urls = (s_cover_downloader_urls_buffer[0] != '\0');
		bool start_enabled;
		{
			std::lock_guard<std::mutex> lock(s_cover_downloader_mutex);
			start_enabled = !s_cover_downloader_downloading && has_urls;
		}

		if (is_downloading)
		{
			if (ActiveButton(FSUI_ICONSTR(ICON_FA_STOP, "Stop"), false))
			{
				{
					std::lock_guard<std::mutex> lock(s_cover_downloader_mutex);
					s_cover_downloader_downloading = false;
				}
				if (s_cover_downloader_thread && s_cover_downloader_thread->joinable())
					s_cover_downloader_thread->join();
				s_cover_downloader_thread.reset();
			}
		}
		else
		{
			if (ActiveButton(FSUI_ICONSTR(ICON_FA_PLAY, "Start"), false, start_enabled))
			{
				std::vector<std::string> urls;
				std::string urls_text(s_cover_downloader_urls_buffer.data());
				for (const auto& line : StringUtil::SplitString(urls_text, '\n', true))
				{
					if (!line.empty())
						urls.push_back(std::string(line));
				}

				if (s_cover_downloader_thread && s_cover_downloader_thread->joinable())
				{
					s_cover_downloader_thread->join();
					s_cover_downloader_thread.reset();
				}

				bool should_start_download = false;
				{
					std::lock_guard<std::mutex> lock(s_cover_downloader_mutex);
					if (!s_cover_downloader_downloading)
					{
						s_cover_downloader_progress_max = 0;
						s_cover_downloader_progress_value = 0;
						s_cover_downloader_status.clear();
						s_cover_downloader_has_error = false;
						s_cover_downloader_downloading = true;
						should_start_download = true;
					}
				}

				if (should_start_download)
					s_cover_downloader_thread = std::make_unique<std::thread>(CoverDownloaderThreadFunc, urls);
			}
		}

		if (ActiveButton(FSUI_ICONSTR(ICON_FA_XMARK, "Close"), false))
		{
			is_open = false;
		}

		EndMenuButtons();
		ImGui::PopStyleColor(1);

		ImGui::EndPopup();
	}
	else
	{
		is_open = false;
	}

	ImGui::PopStyleColor(4);
	ImGui::PopStyleVar(4);
	ImGui::PopFont();

	if (!is_open)
	{
		ImGui::CloseCurrentPopup();
		s_cover_downloader_open = false;
		CloseCoverDownloaderWindow();
	}
}

bool FullscreenUI::OpenAchievementsWindow()
{
	if (!VMManager::HasValidVM() || !Achievements::IsActive())
		return false;

	MTGS::RunOnGSThread([]() {
		if (!ImGuiManager::InitializeFullscreenUI())
			return;

		SwitchToAchievementsWindow();
	});

	return true;
}

bool FullscreenUI::IsAchievementsWindowOpen()
{
	return (s_current_main_window == MainWindowType::Achievements);
}

void FullscreenUI::SwitchToAchievementsWindow()
{
	if (!VMManager::HasValidVM())
		return;

	if (!Achievements::HasAchievements())
	{
		ShowToast(ICON_FA_TROPHY, FSUI_STR("This game has no achievements."));
		return;
	}

	if (!Achievements::PrepareAchievementsWindow())
		return;

	if (s_current_main_window != MainWindowType::PauseMenu)
	{
		PauseForMenuOpen(false);
		ForceKeyNavEnabled();
	}

	s_current_main_window = MainWindowType::Achievements;
	QueueResetFocus(FocusResetType::WindowChanged);
}

bool FullscreenUI::OpenLeaderboardsWindow()
{
	if (!VMManager::HasValidVM() || !Achievements::IsActive())
		return false;

	MTGS::RunOnGSThread([]() {
		if (!ImGuiManager::InitializeFullscreenUI())
			return;

		SwitchToLeaderboardsWindow();
	});

	return true;
}

bool FullscreenUI::IsLeaderboardsWindowOpen()
{
	return (s_current_main_window == MainWindowType::Leaderboards);
}

void FullscreenUI::SwitchToLeaderboardsWindow()
{
	if (!VMManager::HasValidVM())
		return;

	if (!Achievements::HasLeaderboards())
	{
		ShowToast(ICON_FA_TROPHY, FSUI_STR("This game has no leaderboards."));
		return;
	}

	if (!Achievements::PrepareLeaderboardsWindow())
		return;

	if (s_current_main_window != MainWindowType::PauseMenu)
	{
		PauseForMenuOpen(false);
		ForceKeyNavEnabled();
	}

	s_current_main_window = MainWindowType::Leaderboards;
	QueueResetFocus(FocusResetType::WindowChanged);
}

void FullscreenUI::ReportStateLoadError(const std::string& message, std::optional<s32> slot, bool backup)
{
	MTGS::RunOnGSThread([message, slot, backup]() {
		const bool prompt_on_error = Host::GetBaseBoolSettingValue("UI", "PromptOnStateLoadSaveFailure", true);
		if (!prompt_on_error || !ImGuiManager::InitializeFullscreenUI())
		{
			SaveState_ReportLoadErrorOSD(message, slot, backup);
			return;
		}

		std::string title;
		if (slot.has_value())
		{
			if (backup)
				title = fmt::format(FSUI_FSTR("Failed to Load State From Backup Slot {}"), *slot);
			else
				title = fmt::format(FSUI_FSTR("Failed to Load State From Slot {}"), *slot);
		}
		else
		{
			title = FSUI_STR("Failed to Load State");
		}

		ImGuiFullscreen::InfoMessageDialogCallback callback;
		if (VMManager::GetState() == VMState::Running)
		{
			Host::RunOnCPUThread([]() { VMManager::SetPaused(true); });
			callback = []() {
				Host::RunOnCPUThread([]() { VMManager::SetPaused(false); });
			};
		}

		ImGuiFullscreen::OpenInfoMessageDialog(
			fmt::format("{} {}", ICON_FA_TRIANGLE_EXCLAMATION, title),
			std::move(message), std::move(callback));
	});
}

void FullscreenUI::ReportStateSaveError(const std::string& message, std::optional<s32> slot)
{
	MTGS::RunOnGSThread([message, slot]() {
		const bool prompt_on_error = Host::GetBaseBoolSettingValue("UI", "PromptOnStateLoadSaveFailure", true);
		if (!prompt_on_error || !ImGuiManager::InitializeFullscreenUI())
		{
			SaveState_ReportSaveErrorOSD(message, slot);
			return;
		}

		std::string title;
		if (slot.has_value())
			title = fmt::format(FSUI_FSTR("Failed to Save State To Slot {}"), *slot);
		else
			title = FSUI_STR("Failed to Save State");

		ImGuiFullscreen::InfoMessageDialogCallback callback;
		if (VMManager::GetState() == VMState::Running)
		{
			Host::RunOnCPUThread([]() { VMManager::SetPaused(true); });
			callback = []() {
				Host::RunOnCPUThread([]() { VMManager::SetPaused(false); });
			};
		}

		ImGuiFullscreen::OpenInfoMessageDialog(
			fmt::format("{} {}", ICON_FA_TRIANGLE_EXCLAMATION, title),
			std::move(message), std::move(callback));
	});
}

////////////////////////////////////////////////////////////////////////////////////////////////////////////////
// Translation String Area
// To avoid having to type T_RANSLATE("FullscreenUI", ...) everywhere, we use the shorter macros in the internal
// header file, then preprocess and generate a bunch of noops here to define the strings. Sadly that means
// the view in Linguist is gonna suck, but you can search the file for the string for more context.
////////////////////////////////////////////////////////////////////////////////////////////////////////////////

#if 0
// TRANSLATION-STRING-AREA-BEGIN
TRANSLATE_NOOP("FullscreenUI", "Error");
TRANSLATE_NOOP("FullscreenUI", "Could not find any CD/DVD-ROM devices. Please ensure you have a drive connected and sufficient permissions to access it.");
TRANSLATE_NOOP("FullscreenUI", "Your memory card is still saving data.\n\nWARNING: Shutting down now can IRREVERSIBLY CORRUPT YOUR MEMORY CARD.\n\nYou are strongly advised to select 'No' and let the save finish.\n\nDo you want to shutdown anyway and IRREVERSIBLY CORRUPT YOUR MEMORY CARD?");
TRANSLATE_NOOP("FullscreenUI", "No save present in this slot.");
TRANSLATE_NOOP("FullscreenUI", "No save states found.");
TRANSLATE_NOOP("FullscreenUI", "Failed to delete save state.");
TRANSLATE_NOOP("FullscreenUI", "Scanning for new games...");
TRANSLATE_NOOP("FullscreenUI", "empty title");
TRANSLATE_NOOP("FullscreenUI", "no serial");
TRANSLATE_NOOP("FullscreenUI", "Failed to copy text to clipboard.");
TRANSLATE_NOOP("FullscreenUI", "Download Failed");
TRANSLATE_NOOP("FullscreenUI", "This game has no achievements.");
TRANSLATE_NOOP("FullscreenUI", "This game has no leaderboards.");
TRANSLATE_NOOP("FullscreenUI", "Failed to Load State");
TRANSLATE_NOOP("FullscreenUI", "Failed to Save State");
TRANSLATE_NOOP("FullscreenUI", "Game List");
TRANSLATE_NOOP("FullscreenUI", "Launch a game from images scanned from your game directories.");
TRANSLATE_NOOP("FullscreenUI", "Start Game");
TRANSLATE_NOOP("FullscreenUI", "Launch a game from a file, disc, or starts the console without any disc inserted.");
TRANSLATE_NOOP("FullscreenUI", "Settings");
TRANSLATE_NOOP("FullscreenUI", "Changes settings for the application.");
TRANSLATE_NOOP("FullscreenUI", "Exit");
TRANSLATE_NOOP("FullscreenUI", "Return to desktop mode, or exit the application.");
TRANSLATE_NOOP("FullscreenUI", "Start File");
TRANSLATE_NOOP("FullscreenUI", "Launch a game by selecting a file/disc image.");
TRANSLATE_NOOP("FullscreenUI", "Start Disc");
TRANSLATE_NOOP("FullscreenUI", "Start a game from a disc in your PC's DVD drive.");
TRANSLATE_NOOP("FullscreenUI", "Start BIOS");
TRANSLATE_NOOP("FullscreenUI", "Start the console without any disc inserted.");
TRANSLATE_NOOP("FullscreenUI", "Back");
TRANSLATE_NOOP("FullscreenUI", "Return to the previous menu.");
TRANSLATE_NOOP("FullscreenUI", "Exit PCSX2");
TRANSLATE_NOOP("FullscreenUI", "Completely exits the application, returning you to your desktop.");
TRANSLATE_NOOP("FullscreenUI", "Desktop Mode");
TRANSLATE_NOOP("FullscreenUI", "Exits Big Picture mode, returning to the desktop interface.");
TRANSLATE_NOOP("FullscreenUI", "Recording");
TRANSLATE_NOOP("FullscreenUI", "Load State");
TRANSLATE_NOOP("FullscreenUI", "Save State");
TRANSLATE_NOOP("FullscreenUI", "Load Resume State");
TRANSLATE_NOOP("FullscreenUI", "A resume save state created at %s was found.\n\nDo you want to load this save and continue?");
TRANSLATE_NOOP("FullscreenUI", "No Game Selected");
TRANSLATE_NOOP("FullscreenUI", "Region: ");
TRANSLATE_NOOP("FullscreenUI", "Compatibility: ");
TRANSLATE_NOOP("FullscreenUI", "Game List Settings");
TRANSLATE_NOOP("FullscreenUI", "Search Directories");
TRANSLATE_NOOP("FullscreenUI", "Adds a new directory to the game search list.");
TRANSLATE_NOOP("FullscreenUI", "Scanning Subdirectories");
TRANSLATE_NOOP("FullscreenUI", "Not Scanning Subdirectories");
TRANSLATE_NOOP("FullscreenUI", "List Settings");
TRANSLATE_NOOP("FullscreenUI", "Sets which view the game list will open to.");
TRANSLATE_NOOP("FullscreenUI", "Determines which field the game list will be sorted by.");
TRANSLATE_NOOP("FullscreenUI", "Reverses the game list sort order from the default (usually ascending to descending).");
TRANSLATE_NOOP("FullscreenUI", "Shows Titles for Games when in Game Grid View Mode");
TRANSLATE_NOOP("FullscreenUI", "Only displays games marked as favorites in the list and grid.");
TRANSLATE_NOOP("FullscreenUI", "Shows a star icon in the game list on favorited games.");
TRANSLATE_NOOP("FullscreenUI", "Shows a gear icon in the game list on games with custom settings applied.");
TRANSLATE_NOOP("FullscreenUI", "Operations");
TRANSLATE_NOOP("FullscreenUI", "Identifies any new files added to the game directories.");
TRANSLATE_NOOP("FullscreenUI", "Forces a full rescan of all games previously identified.");
TRANSLATE_NOOP("FullscreenUI", "About PCSX2");
TRANSLATE_NOOP("FullscreenUI", "PCSX2 is a free and open-source PlayStation 2 (PS2) emulator. Its purpose is to emulate the PS2's hardware, using a combination of MIPS CPU Interpreters, Recompilers and a Virtual Machine which manages hardware states and PS2 system memory. This allows you to play PS2 games on your PC, with many additional features and benefits.");
TRANSLATE_NOOP("FullscreenUI", "PlayStation 2 and PS2 are registered trademarks of Sony Interactive Entertainment. This application is not affiliated in any way with Sony Interactive Entertainment.");
TRANSLATE_NOOP("FullscreenUI", "PCSX2 can automatically download covers for games which do not currently have a cover set. We do not host any cover images, the user must provide their own source for images.");
TRANSLATE_NOOP("FullscreenUI", "Enter one or more cover image URL templates below. Variables such as ${serial} and ${title} are supported. See the Qt Cover Downloader for more information.");
TRANSLATE_NOOP("FullscreenUI", "URLs:");
TRANSLATE_NOOP("FullscreenUI", "Saves covers using the game's title instead of serial number.");
TRANSLATE_NOOP("FullscreenUI", "Downloading covers...");
TRANSLATE_NOOP("FullscreenUI", "An error occurred while saving game settings:\n{}");
TRANSLATE_NOOP("FullscreenUI", "An error occurred while deleting empty game settings:\n{}");
TRANSLATE_NOOP("FullscreenUI", "{} is not a valid disc image.");
TRANSLATE_NOOP("FullscreenUI", "This Session: {}");
TRANSLATE_NOOP("FullscreenUI", "All Time: {}");
TRANSLATE_NOOP("FullscreenUI", "Save Slot {0}");
TRANSLATE_NOOP("FullscreenUI", "{0} Slot {1}");
TRANSLATE_NOOP("FullscreenUI", "Saved {}");
TRANSLATE_NOOP("FullscreenUI", "{} does not exist.");
TRANSLATE_NOOP("FullscreenUI", "{} deleted.");
TRANSLATE_NOOP("FullscreenUI", "Failed to delete {}.");
TRANSLATE_NOOP("FullscreenUI", "File: {}");
TRANSLATE_NOOP("FullscreenUI", "CRC: {:08X}");
TRANSLATE_NOOP("FullscreenUI", "Time Played: {}");
TRANSLATE_NOOP("FullscreenUI", "Last Played: {}");
TRANSLATE_NOOP("FullscreenUI", "Size: {:.2f} MB");
TRANSLATE_NOOP("FullscreenUI", "Are you sure you want to reset the play time for '{}' ({})?\n\nYour current play time is {}.\n\nThis action cannot be undone.");
TRANSLATE_NOOP("FullscreenUI", "Version: {}");
TRANSLATE_NOOP("FullscreenUI", "Error: {}");
TRANSLATE_NOOP("FullscreenUI", "Warning: {}");
TRANSLATE_NOOP("FullscreenUI", "Failed to Load State From Backup Slot {}");
TRANSLATE_NOOP("FullscreenUI", "Failed to Load State From Slot {}");
TRANSLATE_NOOP("FullscreenUI", "Failed to Save State To Slot {}");
TRANSLATE_NOOP("FullscreenUI", "Capture");
TRANSLATE_NOOP("FullscreenUI", "Game Grid");
TRANSLATE_NOOP("FullscreenUI", "Type");
TRANSLATE_NOOP("FullscreenUI", "Serial");
TRANSLATE_NOOP("FullscreenUI", "Title");
TRANSLATE_NOOP("FullscreenUI", "File Title");
TRANSLATE_NOOP("FullscreenUI", "CRC");
TRANSLATE_NOOP("FullscreenUI", "Time Played");
TRANSLATE_NOOP("FullscreenUI", "Last Played");
TRANSLATE_NOOP("FullscreenUI", "Size");
TRANSLATE_NOOP("FullscreenUI", "Change Selection");
TRANSLATE_NOOP("FullscreenUI", "Select");
TRANSLATE_NOOP("FullscreenUI", "Cancel");
TRANSLATE_NOOP("FullscreenUI", "Parent Directory");
TRANSLATE_NOOP("FullscreenUI", "Enter Value");
TRANSLATE_NOOP("FullscreenUI", "About");
TRANSLATE_NOOP("FullscreenUI", "Navigate");
TRANSLATE_NOOP("FullscreenUI", "Toggle Fullscreen");
TRANSLATE_NOOP("FullscreenUI", "Load Global State");
TRANSLATE_NOOP("FullscreenUI", "Return To Game");
TRANSLATE_NOOP("FullscreenUI", "Select State");
TRANSLATE_NOOP("FullscreenUI", "Options");
TRANSLATE_NOOP("FullscreenUI", "Load/Save State");
TRANSLATE_NOOP("FullscreenUI", "Select Game");
TRANSLATE_NOOP("FullscreenUI", "Cover Downloader");
TRANSLATE_NOOP("FullscreenUI", "Refresh List");
TRANSLATE_NOOP("FullscreenUI", "Change View");
TRANSLATE_NOOP("FullscreenUI", "Launch Options");
TRANSLATE_NOOP("FullscreenUI", "Startup Error");
TRANSLATE_NOOP("FullscreenUI", "Select Disc Image");
TRANSLATE_NOOP("FullscreenUI", "Select Disc Drive");
TRANSLATE_NOOP("FullscreenUI", "WARNING: Memory Card Busy");
TRANSLATE_NOOP("FullscreenUI", "Resume Game");
TRANSLATE_NOOP("FullscreenUI", "Achievements");
TRANSLATE_NOOP("FullscreenUI", "Emulation");
TRANSLATE_NOOP("FullscreenUI", "Close Game");
TRANSLATE_NOOP("FullscreenUI", "Exit Without Saving");
TRANSLATE_NOOP("FullscreenUI", "Back To Pause Menu");
TRANSLATE_NOOP("FullscreenUI", "Reset System");
TRANSLATE_NOOP("FullscreenUI", "Exit And Save State");
TRANSLATE_NOOP("FullscreenUI", "Leaderboards");
TRANSLATE_NOOP("FullscreenUI", "Save Screenshot");
TRANSLATE_NOOP("FullscreenUI", "Stop Recording");
TRANSLATE_NOOP("FullscreenUI", "Start Recording");
TRANSLATE_NOOP("FullscreenUI", "Toggle Frame Limit");
TRANSLATE_NOOP("FullscreenUI", "Switch To Software Renderer");
TRANSLATE_NOOP("FullscreenUI", "Switch To Hardware Renderer");
TRANSLATE_NOOP("FullscreenUI", "Change Disc");
TRANSLATE_NOOP("FullscreenUI", "Game Properties");
TRANSLATE_NOOP("FullscreenUI", "Global Settings");
TRANSLATE_NOOP("FullscreenUI", "Delete Save");
TRANSLATE_NOOP("FullscreenUI", "Close Menu");
TRANSLATE_NOOP("FullscreenUI", "Default Boot");
TRANSLATE_NOOP("FullscreenUI", "Delete State");
TRANSLATE_NOOP("FullscreenUI", "Remove from Favorites");
TRANSLATE_NOOP("FullscreenUI", "Add to Favorites");
TRANSLATE_NOOP("FullscreenUI", "Fast Boot");
TRANSLATE_NOOP("FullscreenUI", "Full Boot");
TRANSLATE_NOOP("FullscreenUI", "Reset Play Time");
TRANSLATE_NOOP("FullscreenUI", "Confirm Reset");
TRANSLATE_NOOP("FullscreenUI", "Add Search Directory");
TRANSLATE_NOOP("FullscreenUI", "Open in File Browser");
TRANSLATE_NOOP("FullscreenUI", "Disable Subdirectory Scanning");
TRANSLATE_NOOP("FullscreenUI", "Enable Subdirectory Scanning");
TRANSLATE_NOOP("FullscreenUI", "Remove From List");
TRANSLATE_NOOP("FullscreenUI", "Default View");
TRANSLATE_NOOP("FullscreenUI", "Sort By");
TRANSLATE_NOOP("FullscreenUI", "Sort Reversed");
TRANSLATE_NOOP("FullscreenUI", "Show Titles");
TRANSLATE_NOOP("FullscreenUI", "Favorites Only");
TRANSLATE_NOOP("FullscreenUI", "Show Favorite Icons");
TRANSLATE_NOOP("FullscreenUI", "Show Custom Settings Icons");
TRANSLATE_NOOP("FullscreenUI", "Scan For New Games");
TRANSLATE_NOOP("FullscreenUI", "Rescan All Games");
TRANSLATE_NOOP("FullscreenUI", "Website");
TRANSLATE_NOOP("FullscreenUI", "Support Forums");
TRANSLATE_NOOP("FullscreenUI", "GitHub Repository");
TRANSLATE_NOOP("FullscreenUI", "License");
TRANSLATE_NOOP("FullscreenUI", "Close");
TRANSLATE_NOOP("FullscreenUI", "Use Title File Names");
TRANSLATE_NOOP("FullscreenUI", "Stop");
TRANSLATE_NOOP("FullscreenUI", "Start");
// TRANSLATION-STRING-AREA-END
#endif
