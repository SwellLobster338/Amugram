//
// Copyright (c) Fela Ameghino 2015-2026
//
// Distributed under the GNU General Public License v3.0. (See accompanying
// file LICENSE or copy at https://www.gnu.org/licenses/gpl-3.0.txt)
//

using System;
using Amugram.Common;
using Amugram.ViewModels;
using Amugram.Services;
using Amugram.Controls;
using Amugram.ViewModels.Settings;
using Windows.System;
using Windows.UI.Xaml;

namespace Amugram.Views.Desktop
{
    public sealed partial class DesktopPowerSavingPage : HostedPage
    {
        public DesktopPowerSavingViewModel ViewModel => DataContext as DesktopPowerSavingViewModel;

        public DesktopPowerSavingPage()
        {
            InitializeComponent();
            var account = TLContainer.Current.Resolve<SettingsViewModel>();
            DataContext = new DesktopPowerSavingViewModel(account.ProtoService, account.CacheService, account.Settings, account.Aggregator);
        }

        private static string Label(string key) => LocaleService.Current.GetString("Desktop." + key);

        #region Binding

        private string ConvertAnimationsFooter(bool enabled)
        {
            if (enabled)
            {
                return Label("LiteOptionsAnimationEffectsInfo");
            }

            return Label("LiteOptionsAnimationEffectsDisabled");
        }

        #endregion

        private async void HeaderedControl_Click(object sender, RoutedEventArgs e)
        {
            await Launcher.LaunchUriAsync(new Uri("ms-settings://easeofaccess-visualeffects"));
        }
    }
}
