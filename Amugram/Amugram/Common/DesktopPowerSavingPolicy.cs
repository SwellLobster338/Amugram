//
// Copyright (c) Fela Ameghino 2015-2026
//
// Distributed under the GNU General Public License v3.0. (See accompanying
// file LICENSE or copy at https://www.gnu.org/licenses/gpl-3.0.txt)
//

using System;
using Amugram.Services;
using Windows.ApplicationModel.Core;
using Windows.UI.Core;
using Windows.System.Power;
using Windows.UI.Composition;
using Windows.UI.ViewManagement;

namespace Amugram.Common
{
    public enum DesktopPowerSavingMode
    {
        Off,
        Auto
    }

    public enum DesktopPowerSavingStatus
    {
        Off,
        On
    }

    public partial class DesktopPowerSavingPolicy
    {
        private static bool m_isDisabledByPolicy;
        private static bool m_isDesktopPowerSavingMode;

        private static readonly bool m_energySaverStatusChangedRevokerValid;
        private static readonly CompositionCapabilities m_compositionCapabilities;
        private static readonly UISettings m_uiSettings;

        private static readonly CoreDispatcher m_dispatcher;


        static DesktopPowerSavingPolicy()
        {
            try { m_dispatcher = CoreApplication.MainView.CoreWindow.Dispatcher; } catch { }
            DesktopPowerSavingPreferences.Migrate();

            try
            {
                PowerManager.EnergySaverStatusChanged += PowerManager_EnergySaverStatusChanged;
                m_energySaverStatusChangedRevokerValid = true;
            }
            catch
            {

            }

            try
            {
                m_compositionCapabilities = CompositionCapabilities.GetForCurrentView();
                m_compositionCapabilities.Changed += CompositionCapabilities_Changed;
            }
            catch { }

            try
            {
                m_uiSettings = new UISettings();
                if (Windows.Foundation.Metadata.ApiInformation.IsEventPresent("Windows.UI.ViewManagement.UISettings", "AdvancedEffectsEnabledChanged"))
                    m_uiSettings.AdvancedEffectsEnabledChanged += UISettings_AdvancedEffectsEnabledChanged;
            }
            catch { }

            m_areMaterialsEnabled = AreMaterialsEnabled;

            UpdatePolicy();
        }

        private static void PowerManager_EnergySaverStatusChanged(object sender, object e)
        {
            UpdatePolicyByDispatcher();
        }

        private static void CompositionCapabilities_Changed(CompositionCapabilities sender, object args)
        {
            UpdatePolicyByDispatcher();
        }

        private static void UISettings_AdvancedEffectsEnabledChanged(UISettings sender, object args)
        {
            UpdatePolicyByDispatcher();
        }

        private static void UpdatePolicyByDispatcher()
        {
            if (m_dispatcher == null) return;
            if (m_dispatcher.HasThreadAccess)
            {
                UpdatePolicy();
            }
            else
            {
                var pending = m_dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => UpdatePolicy());
            }
        }

        // Internal MUX logic: https://github.com/microsoft/microsoft-ui-xaml/blob/main/dev/Lights/MaterialHelper.cpp
        private static void UpdatePolicy()
        {
            var isEnergySaverMode = !m_energySaverStatusChangedRevokerValid || PowerManager.EnergySaverStatus == EnergySaverStatus.On;
            var areEffectsFast = m_compositionCapabilities != null && m_compositionCapabilities.AreEffectsFast();
            var advancedEffectsEnabled = m_uiSettings == null || m_uiSettings.AdvancedEffectsEnabled;

            // This applies only to visual effects
            var isDisabledByPolicy = Mode == DesktopPowerSavingMode.Auto && (isEnergySaverMode || !areEffectsFast || !advancedEffectsEnabled);

            // This applies to all the rest
            var isDesktopPowerSavingMode = Mode == DesktopPowerSavingMode.Auto && isEnergySaverMode;

            if (m_isDisabledByPolicy != isDisabledByPolicy)
            {
                m_isDisabledByPolicy = isDisabledByPolicy;
                m_isDesktopPowerSavingMode = isDesktopPowerSavingMode;
                Changed?.Invoke(null, EventArgs.Empty);

                RaiseAreMaterialsEnabledChanged();
            }
            else if (m_isDesktopPowerSavingMode != isDesktopPowerSavingMode)
            {
                m_isDesktopPowerSavingMode = isDesktopPowerSavingMode;
                Changed?.Invoke(null, EventArgs.Empty);
            }
        }

        public static bool SystemAnimationsEnabled => m_uiSettings == null || m_uiSettings.AnimationsEnabled;

        public static bool IsSupported => m_energySaverStatusChangedRevokerValid && PowerManager.BatteryStatus != BatteryStatus.NotPresent;

        public static DesktopPowerSavingStatus Status => m_isDesktopPowerSavingMode ? DesktopPowerSavingStatus.On : DesktopPowerSavingStatus.Off;

        public static bool IsDisabledByPolicy => m_isDisabledByPolicy;

        public static DesktopPowerSavingMode Mode
        {
            get => DesktopPowerSavingPreferences.IsPowerSavingEnabled ? DesktopPowerSavingMode.Auto : DesktopPowerSavingMode.Off;
            set
            {
                DesktopPowerSavingPreferences.IsPowerSavingEnabled = value == DesktopPowerSavingMode.Auto;
                UpdatePolicyByDispatcher();
            }
        }

        public static event EventHandler Changed;

        private static bool m_areMaterialsEnabled;
        public static bool AreMaterialsEnabled
        {
            get => DesktopPowerSavingPreferences.AreMaterialsEnabled && !m_isDisabledByPolicy;
            set
            {
                DesktopPowerSavingPreferences.AreMaterialsEnabled = value;
                RaiseAreMaterialsEnabledChanged();
            }
        }

        private static void RaiseAreMaterialsEnabledChanged()
        {
            if (m_areMaterialsEnabled != AreMaterialsEnabled)
            {
                m_areMaterialsEnabled = AreMaterialsEnabled;
                Changed?.Invoke(null, EventArgs.Empty);
            }
        }

        public static bool AutoPlayVideos
        {
            get => DesktopPowerSavingPreferences.AutoPlayVideos && !m_isDesktopPowerSavingMode;
            set
            {
                DesktopPowerSavingPreferences.AutoPlayVideos = value;
                RaisePropertyChanged();
            }
        }

        public static bool AutoPlayAnimations
        {
            get => DesktopPowerSavingPreferences.AutoPlayAnimations && !m_isDesktopPowerSavingMode;
            set
            {
                DesktopPowerSavingPreferences.AutoPlayAnimations = value;
                RaisePropertyChanged();
            }
        }

        public static bool AutoPlayStickers
        {
            get => DesktopPowerSavingPreferences.AutoPlayStickers && !m_isDesktopPowerSavingMode;
            set
            {
                DesktopPowerSavingPreferences.AutoPlayStickers = value;
                RaisePropertyChanged();
            }
        }

        public static bool AutoPlayStickersInChats
        {
            get => DesktopPowerSavingPreferences.AutoPlayStickersInChats && !m_isDesktopPowerSavingMode;
            set
            {
                DesktopPowerSavingPreferences.AutoPlayStickersInChats = value;
                RaisePropertyChanged();
            }
        }

        public static bool AutoPlayEmoji
        {
            get => DesktopPowerSavingPreferences.AutoPlayEmoji && !m_isDesktopPowerSavingMode;
            set
            {
                DesktopPowerSavingPreferences.AutoPlayEmoji = value;
                RaisePropertyChanged();
            }
        }

        public static bool AutoPlayEmojiInChats
        {
            get => DesktopPowerSavingPreferences.AutoPlayEmojiInChats && !m_isDesktopPowerSavingMode;
            set
            {
                DesktopPowerSavingPreferences.AutoPlayEmojiInChats = value;
                RaisePropertyChanged();
            }
        }

        public static bool AreSmoothTransitionsEnabled
        {
            get => DesktopPowerSavingPreferences.AreSmoothTransitionsEnabled && m_uiSettings.AnimationsEnabled && !m_isDesktopPowerSavingMode;
            set
            {
                DesktopPowerSavingPreferences.AreSmoothTransitionsEnabled = value;
                RaisePropertyChanged();
            }
        }

        public static bool AreCallsAnimated
        {
            get => DesktopPowerSavingPreferences.AreCallsAnimated && !m_isDesktopPowerSavingMode;
            set
            {
                DesktopPowerSavingPreferences.AreCallsAnimated = value;
                RaisePropertyChanged();
            }
        }

        private static void RaisePropertyChanged()
        {
            Changed?.Invoke(null, EventArgs.Empty);
        }
    }
}
