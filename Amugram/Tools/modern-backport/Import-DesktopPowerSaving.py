"""Source power-saving policy/settings, adapted to Mobile's CoreDispatcher."""
from pathlib import Path
import re

here = Path(__file__).resolve().parent
root = here.parents[1] / 'Amugram'
source = here / 'upstream/unigram-desktop-current/Telegram'
body = (source / 'Common/PowerSavingPolicy.cs').read_text(encoding='utf-8-sig')
body = body.replace('Telegram.Services', 'Amugram.Services').replace('namespace Telegram.Common', 'namespace Amugram.Common')
body = body.replace('PowerSavingPolicy', 'DesktopPowerSavingPolicy').replace('PowerSavingMode', 'DesktopPowerSavingMode').replace('PowerSavingStatus', 'DesktopPowerSavingStatus')
body = body.replace('AppSettings.', 'DesktopPowerSavingPreferences.')
body = body.replace('        public static bool IsSupported =>', '        public static bool SystemAnimationsEnabled => m_uiSettings == null || m_uiSettings.AnimationsEnabled;\n\n        public static bool IsSupported =>')
body = body.replace('using Windows.System;', 'using Windows.ApplicationModel.Core;\nusing Windows.UI.Core;')
body = body.replace('DispatcherQueue m_dispatcher', 'CoreDispatcher m_dispatcher').replace('DispatcherQueue.GetForCurrentThread()', 'CoreApplication.MainView.CoreWindow.Dispatcher')
body = body.replace('m_dispatcher.TryEnqueue(DispatcherQueuePriority.Normal, UpdatePolicy);', 'var pending = m_dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => UpdatePolicy());')
body = body.replace('var isDisabledByPolicy = Mode switch\n            {\n                DesktopPowerSavingMode.Auto => isEnergySaverMode || !areEffectsFast || !advancedEffectsEnabled,\n                _ => false\n            };', 'var isDisabledByPolicy = Mode == DesktopPowerSavingMode.Auto && (isEnergySaverMode || !areEffectsFast || !advancedEffectsEnabled);')
body = body.replace('var isPowerSavingMode = Mode switch\n            {\n                DesktopPowerSavingMode.Auto => isEnergySaverMode,\n                _ => false\n            };', 'var isPowerSavingMode = Mode == DesktopPowerSavingMode.Auto && isEnergySaverMode;')
body = body.replace('var isDesktopPowerSavingMode = Mode switch\n            {\n                DesktopPowerSavingMode.Auto => isEnergySaverMode,\n                _ => false\n            };', 'var isDesktopPowerSavingMode = Mode == DesktopPowerSavingMode.Auto && isEnergySaverMode;')
body = body.replace('NightModeService.Current.Update(false, false);', 'Changed?.Invoke(null, EventArgs.Empty);')
body = body.replace('        private static void RaisePropertyChanged()\n        {\n\n        }', '        private static void RaisePropertyChanged()\n        {\n            Changed?.Invoke(null, EventArgs.Empty);\n        }')
body = body.replace('            m_dispatcher = CoreApplication.MainView.CoreWindow.Dispatcher;', '''            m_dispatcher = CoreApplication.MainView.CoreWindow.Dispatcher;
            DesktopPowerSavingPreferences.Migrate();''')
body = body.replace('            m_dispatcher = CoreApplication.MainView.CoreWindow.Dispatcher;', '            try { m_dispatcher = CoreApplication.MainView.CoreWindow.Dispatcher; } catch { }')
body = body.replace('''            m_compositionCapabilities = CompositionCapabilities.GetForCurrentView();
            m_compositionCapabilities.Changed += CompositionCapabilities_Changed;''', '''            try
            {
                m_compositionCapabilities = CompositionCapabilities.GetForCurrentView();
                m_compositionCapabilities.Changed += CompositionCapabilities_Changed;
            }
            catch { }''')
body = body.replace('''            m_uiSettings = new UISettings();
            m_uiSettings.AdvancedEffectsEnabledChanged += UISettings_AdvancedEffectsEnabledChanged;''', '''            try
            {
                m_uiSettings = new UISettings();
                if (Windows.Foundation.Metadata.ApiInformation.IsEventPresent("Windows.UI.ViewManagement.UISettings", "AdvancedEffectsEnabledChanged"))
                    m_uiSettings.AdvancedEffectsEnabledChanged += UISettings_AdvancedEffectsEnabledChanged;
            }
            catch { }''')
body = body.replace('            if (m_dispatcher.HasThreadAccess)', '            if (m_dispatcher == null) return;\n            if (m_dispatcher.HasThreadAccess)')
(root / 'Common/DesktopPowerSavingPolicy.cs').write_text(body, encoding='utf-8-sig')

body = (source / 'ViewModels/Settings/SettingsPowerSavingViewModel.cs').read_text(encoding='utf-8-sig')
body = body.replace('using Telegram.', 'using Amugram.').replace('namespace Telegram.ViewModels.Settings', 'namespace Amugram.ViewModels.Settings')
body = body.replace('SettingsPowerSavingViewModel', 'DesktopPowerSavingViewModel').replace(': ViewModelBase', ': TLViewModelBase')
body = body.replace('PowerSavingPolicy', 'DesktopPowerSavingPolicy').replace('PowerSavingMode', 'DesktopPowerSavingMode').replace('PowerSavingStatus', 'DesktopPowerSavingStatus')
body = body.replace('IClientService clientService, ISettingsService settingsService, IEventAggregator aggregator', 'IProtoService clientService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator').replace('base(clientService, settingsService, aggregator)', 'base(clientService, cacheService, settingsService, aggregator)')
body = body.replace('using System;', 'using System;\nusing System.Collections.Generic;\nusing Windows.UI.Xaml;\nusing Windows.UI.Core;')
start = body.index('        protected override Task OnNavigatedToAsync')
end = body.index('        private void OnDesktopPowerSavingPolicyChanged', start)
body = body[:start] + '''        public override Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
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

''' + body[end:]
body = re.sub(r'        private void OnAnimationsEnabledChanged\(.*?\n        }\n', '', body, count=1, flags=re.S)
body = body.replace('BootStrapper.Current.UISettings.AnimationsEnabled', 'DesktopPowerSavingPolicy.SystemAnimationsEnabled')
body = body.replace('? null : false;', '? (bool?)null : false;')
(root / 'Views/Desktop/DesktopPowerSavingViewModel.cs').write_text(body, encoding='utf-8-sig')

body = (source / 'Views/Settings/SettingsPowerSavingPage.xaml').read_text(encoding='utf-8-sig')
body = body.replace('Telegram.Views.Settings.SettingsPowerSavingPage', 'Amugram.Views.Desktop.DesktopPowerSavingPage').replace('using:Telegram.', 'using:Amugram.')
body = body.replace(' NavigationMode="Root"', '')
for old, new in [('SettingsPanel', 'DesktopSettingsPanel'), ('HeaderedControl', 'DesktopHeaderedControl'), ('SettingsExpander', 'DesktopSettingsExpander')]:
    body = body.replace('controls:' + old, 'controls:' + new)
body = re.sub(r'\{CustomResource (\w+)\}', r'{CustomResource Desktop.\1}', body)
body = body.replace('    <Grid Background=', '    <local:HostedPage.Header><controls:PageHeader Text="{CustomResource Desktop.PowerUsage}" /></local:HostedPage.Header>\n    <Grid Background=', 1)
body = body.replace('{ThemeResource SettingsPageBackground}', '{ThemeResource PageBackgroundDarkBrush}')
body = re.sub(r'<!--.*?-->', '', body, flags=re.S)
body = body.replace('<CheckBox ', '<controls:DesktopSettingsCheckBox ').replace('Style="{StaticResource SettingsCheckBoxStyle}"', '')
body = body.replace('CornerRadius=', 'Radius=')
body = body.replace('<controls:DesktopSettingsPanel>', '<controls:DesktopSettingsPanel HasTopPadding="False">')
for name in ['Stickers', 'Emoji']:
    body = body.replace('<controls:DesktopSettingsCheckBox IsChecked="{x:Bind ViewModel.AutoPlay' + name + 'All', '<CheckBox MinWidth="0" IsChecked="{x:Bind ViewModel.AutoPlay' + name + 'All')
# The retained Mobile call surface has no ambient call/material effects yet.
# Keep those source preferences in the policy, but do not expose inert switches.
for setting in ['AreCallsAnimated', 'AreMaterialsEnabled']:
    body = re.sub(r'\s*<controls:DesktopSettingsCheckBox IsChecked="\{x:Bind ViewModel\.' + setting + r'.*?/>', '', body, flags=re.S)
(root / 'Views/Desktop/DesktopPowerSavingPage.xaml').write_text('<!-- SettingsPowerSavingPage, Unigram 2738a528, GPL-3.0. -->\n' + body, encoding='utf-8-sig')
body = (source / 'Views/Settings/SettingsPowerSavingPage.xaml.cs').read_text(encoding='utf-8-sig')
body = body.replace('using Telegram.', 'using Amugram.').replace('namespace Telegram.Views.Settings', 'namespace Amugram.Views.Desktop')
body = body.replace('SettingsPowerSavingPage', 'DesktopPowerSavingPage').replace('SettingsPowerSavingViewModel', 'DesktopPowerSavingViewModel').replace('TextUrlClickEventArgs', 'DesktopTextUrlClickEventArgs')
body = body.replace('using System;', 'using System;\nusing Amugram.Common;\nusing Amugram.ViewModels;\nusing Amugram.Services;')
body = body.replace('            Title = Strings.PowerUsage;', '''            var account = TLContainer.Current.Resolve<SettingsViewModel>();
            DataContext = new DesktopPowerSavingViewModel(account.ProtoService, account.CacheService, account.Settings, account.Aggregator);''')
body = re.sub(r'Strings\.([A-Za-z0-9_]+)', r'Label("\1")', body)
body = body.replace('        #region Binding', '        private static string Label(string key) => LocaleService.Current.GetString("Desktop." + key);\n\n        #region Binding')
(root / 'Views/Desktop/DesktopPowerSavingPage.xaml.cs').write_text(body, encoding='utf-8-sig')
project = root / 'Amugram.csproj'
text = project.read_text(encoding='utf-8-sig')
entries = ['    <Compile Include="Common\\DesktopPowerSavingPolicy.cs" />',
           '    <Compile Include="Common\\DesktopMediaVisibility.cs" />',
           '    <Compile Include="Common\\DesktopPowerSavingPreferences.cs" />',
           '    <Compile Include="Views\\Desktop\\DesktopPowerSavingViewModel.cs" />',
           '    <Compile Include="Views\\Desktop\\DesktopPowerSavingPage.xaml.cs"><DependentUpon>DesktopPowerSavingPage.xaml</DependentUpon></Compile>',
           '    <Page Include="Views\\Desktop\\DesktopPowerSavingPage.xaml"><Generator>MSBuild:Compile</Generator><SubType>Designer</SubType></Page>']
for entry in entries:
    if entry.split('>')[0] + '>' not in text:
        text = text.replace('    <Page Include="Themes\\ReplaceRevealBrushes.xaml">', entry + '\n    <Page Include="Themes\\ReplaceRevealBrushes.xaml">')
project.write_text(text, encoding='utf-8-sig')
print('Imported original Desktop power-saving policy, groups and tri-state settings with 15063 event adapters.')
