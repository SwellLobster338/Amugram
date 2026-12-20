//
// Copyright (c) Fela Ameghino 2015-2026
//
// Distributed under the GNU General Public License v3.0. (See accompanying
// file LICENSE or copy at https://www.gnu.org/licenses/gpl-3.0.txt)
//

using System;
using System.Collections.Generic;
using Windows.UI.Xaml;
using Windows.UI.Core;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Amugram.Common;
using Amugram.Navigation;
using Amugram.Navigation.Services;
using Amugram.Services;
using Windows.Foundation.Metadata;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.Settings
{
    public partial class DesktopPowerSavingViewModel : TLViewModelBase
    {
        public DesktopPowerSavingViewModel(IProtoService clientService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(clientService, cacheService, settingsService, aggregator)
        {
        }

        public bool IsAutoSupported => DesktopPowerSavingPolicy.IsSupported;

        public bool IsAutoDisabled => DesktopPowerSavingPolicy.Status == DesktopPowerSavingStatus.Off;

        public bool IsAutoEnabled
        {
            get => DesktopPowerSavingPolicy.Mode == DesktopPowerSavingMode.Auto;
            set => DesktopPowerSavingPolicy.Mode = value ? DesktopPowerSavingMode.Auto : DesktopPowerSavingMode.Off;
        }

        public override Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            DesktopPowerSavingPolicy.Changed -= OnDesktopPowerSavingPolicyChanged;
            DesktopPowerSavingPolicy.Changed += OnDesktopPowerSavingPolicyChanged;
            Window.Current.Activated -= OnWindowActivated;
            Window.Current.Activated += OnWindowActivated;
            return Task.CompletedTask;
        }
        public override Task OnNavigatedFromAsync(IDictionary<string, object> state, bool suspending)
        {
            DesktopPowerSavingPolicy.Changed -= OnDesktopPowerSavingPolicyChanged;
            if (Window.Current != null) Window.Current.Activated -= OnWindowActivated;
            return Task.CompletedTask;
        }

        private void OnDesktopPowerSavingPolicyChanged(object sender, EventArgs e)
        {
            BeginOnUIThread(() =>
            {
                RaisePropertyChanged(nameof(IsAutoDisabled));
                RaisePropertyChanged(string.Empty);
            });
        }


        private void OnWindowActivated(object sender, WindowActivatedEventArgs e)
        {
            RaisePropertyChanged(nameof(AreAnimationsEnabled));
        }

        #region Stickers

        public bool? AutoPlayStickersAll
        {
            get => DesktopPowerSavingPolicy.AutoPlayStickers && DesktopPowerSavingPolicy.AutoPlayStickersInChats ? true : DesktopPowerSavingPolicy.AutoPlayStickers || DesktopPowerSavingPolicy.AutoPlayStickersInChats ? (bool?)null : false;
            set
            {
                if (DesktopPowerSavingPolicy.Status == DesktopPowerSavingStatus.On || value == null)
                {
                    return;
                }

                DesktopPowerSavingPolicy.AutoPlayStickers = DesktopPowerSavingPolicy.AutoPlayStickersInChats = value ?? false;
                RaiseStickersPropertyChanged();
                RaisePropertyChanged(nameof(AutoPlayStickers));
                RaisePropertyChanged(nameof(AutoPlayStickersInChats));
            }
        }

        public bool AutoPlayStickers
        {
            get => DesktopPowerSavingPolicy.AutoPlayStickers;
            set
            {
                if (DesktopPowerSavingPolicy.Status == DesktopPowerSavingStatus.On)
                {
                    return;
                }

                DesktopPowerSavingPolicy.AutoPlayStickers = value;
                RaiseStickersPropertyChanged();
                RaisePropertyChanged(nameof(AutoPlayStickersAll));
            }
        }

        public bool AutoPlayStickersInChats
        {
            get => DesktopPowerSavingPolicy.AutoPlayStickersInChats;
            set
            {
                if (DesktopPowerSavingPolicy.Status == DesktopPowerSavingStatus.On)
                {
                    return;
                }

                DesktopPowerSavingPolicy.AutoPlayStickersInChats = value;
                RaiseStickersPropertyChanged();
                RaisePropertyChanged(nameof(AutoPlayStickersAll));
            }
        }

        public string AutoPlayStickersCount
        {
            get
            {
                var count = 0;
                if (AutoPlayStickers)
                    count++;
                if (AutoPlayStickersInChats)
                    count++;

                return $"{count}/2";
            }
        }

        private void RaiseStickersPropertyChanged([CallerMemberName] string propertyName = null)
        {
            RaisePropertyChanged(propertyName);
            RaisePropertyChanged(nameof(AutoPlayStickersCount));
        }

        #endregion

        #region Emoji

        public bool? AutoPlayEmojiAll
        {
            get => DesktopPowerSavingPolicy.AutoPlayEmoji && DesktopPowerSavingPolicy.AutoPlayEmojiInChats ? true : DesktopPowerSavingPolicy.AutoPlayEmoji || DesktopPowerSavingPolicy.AutoPlayEmojiInChats ? (bool?)null : false;
            set
            {
                if (DesktopPowerSavingPolicy.Status == DesktopPowerSavingStatus.On || value == null)
                {
                    return;
                }

                DesktopPowerSavingPolicy.AutoPlayEmoji = DesktopPowerSavingPolicy.AutoPlayEmojiInChats = value ?? false;
                RaiseEmojiPropertyChanged();
                RaisePropertyChanged(nameof(AutoPlayEmoji));
                RaisePropertyChanged(nameof(AutoPlayEmojiInChats));
            }
        }

        public bool AutoPlayEmoji
        {
            get => DesktopPowerSavingPolicy.AutoPlayEmoji;
            set
            {
                if (DesktopPowerSavingPolicy.Status == DesktopPowerSavingStatus.On)
                {
                    return;
                }

                DesktopPowerSavingPolicy.AutoPlayEmoji = value;
                RaiseEmojiPropertyChanged();
                RaisePropertyChanged(nameof(AutoPlayEmojiAll));
            }
        }

        public bool AutoPlayEmojiInChats
        {
            get => DesktopPowerSavingPolicy.AutoPlayEmojiInChats;
            set
            {
                if (DesktopPowerSavingPolicy.Status == DesktopPowerSavingStatus.On)
                {
                    return;
                }

                DesktopPowerSavingPolicy.AutoPlayEmojiInChats = value;
                RaiseEmojiPropertyChanged();
                RaisePropertyChanged(nameof(AutoPlayEmojiAll));
            }
        }

        public string AutoPlayEmojiCount
        {
            get
            {
                var count = 0;
                if (AutoPlayEmoji)
                    count++;
                if (AutoPlayEmojiInChats)
                    count++;

                return $"{count}/2";
            }
        }

        private void RaiseEmojiPropertyChanged([CallerMemberName] string propertyName = null)
        {
            RaisePropertyChanged(propertyName);
            RaisePropertyChanged(nameof(AutoPlayEmojiCount));
        }

        #endregion

        public bool AutoPlayAnimations
        {
            get => DesktopPowerSavingPolicy.AutoPlayAnimations;
            set
            {
                if (DesktopPowerSavingPolicy.Status == DesktopPowerSavingStatus.On)
                {
                    return;
                }

                DesktopPowerSavingPolicy.AutoPlayAnimations = value;
                RaisePropertyChanged();
            }
        }

        public bool AutoPlayVideos
        {
            get => DesktopPowerSavingPolicy.AutoPlayVideos;
            set
            {
                if (DesktopPowerSavingPolicy.Status == DesktopPowerSavingStatus.On)
                {
                    return;
                }

                DesktopPowerSavingPolicy.AutoPlayVideos = value;
                RaisePropertyChanged();
            }
        }

        public bool AreCallsAnimated
        {
            get => DesktopPowerSavingPolicy.AreCallsAnimated;
            set
            {
                DesktopPowerSavingPolicy.AreCallsAnimated = value;
                RaisePropertyChanged();
            }
        }

        public bool AreMaterialsEnabled
        {
            get => DesktopPowerSavingPolicy.AreMaterialsEnabled;
            set
            {
                DesktopPowerSavingPolicy.AreMaterialsEnabled = value;
                RaisePropertyChanged();
            }
        }

        public bool AreAnimationsEnabled
        {
            get => DesktopPowerSavingPolicy.SystemAnimationsEnabled;
        }

        public bool AreSmoothTransitionsEnabled
        {
            get => DesktopPowerSavingPolicy.AreSmoothTransitionsEnabled;
            set
            {
                DesktopPowerSavingPolicy.AreSmoothTransitionsEnabled = value;
                RaisePropertyChanged();
            }
        }
    }
}
