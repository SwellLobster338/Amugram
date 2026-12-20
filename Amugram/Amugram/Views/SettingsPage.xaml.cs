using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Entities;
using Amugram.ViewModels;
using Amugram.ViewModels.Delegates;
using Amugram.Views.Folders;
using Amugram.Views.Host;
using Amugram.Views.Popups;
using Amugram.Views.Settings;
using Windows.ApplicationModel;
using Windows.Foundation.Metadata;
using Windows.Media.Capture;
using Windows.UI;
using Windows.Storage.Pickers;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Shapes;
using Windows.UI.Xaml.Navigation;

namespace Amugram.Views
{
    public sealed partial class SettingsPage : Page, ISettingsDelegate, IDisposable
    {
        public SettingsViewModel ViewModel => DataContext as SettingsViewModel;

        public SettingsPage()
        {
            StartupDiagnostics.Stage("SettingsPage.xaml.begin");
            try { InitializeComponent(); }
            catch (Exception ex) { StartupDiagnostics.Failure(ex, "SettingsPage.xaml"); throw; }
            AccountHeader.AddHandler(UIElement.PointerPressedEvent, new Windows.UI.Xaml.Input.PointerEventHandler(AccountHeader_PointerPressed), true);
            AccountHeader.AddHandler(UIElement.PointerReleasedEvent, new Windows.UI.Xaml.Input.PointerEventHandler(AccountHeader_PointerReleased), true);
            AccountHeader.AddHandler(UIElement.PointerCanceledEvent, new Windows.UI.Xaml.Input.PointerEventHandler(AccountHeader_PointerCanceled), true);
            AccountHeader.AddHandler(UIElement.PointerCaptureLostEvent, new Windows.UI.Xaml.Input.PointerEventHandler(AccountHeader_PointerCaptureLost), true);
            StartupDiagnostics.Stage("SettingsPage.xaml.done");
            StartupDiagnostics.Stage("SettingsPage.viewmodel.begin");
            DataContext = TLContainer.Current.Resolve<SettingsViewModel, ISettingsDelegate>(this);
            ApplyNavigationService();
            ViewModel.PropertyChanged += ViewModel_PropertyChanged;
            SyncProfileAccentColorButton();
            StartupDiagnostics.Stage("SettingsPage.viewmodel.done");

            NavigationCacheMode = NavigationCacheMode.Required;

            Diagnostics.Text = Package.Current.DisplayName + " " + GetVersion();

            if (ApiInfo.CanUseNewFlyoutPlacementMode)
            {
                PhotoFlyout.Placement = FlyoutPlacementMode.BottomEdgeAlignedRight;
            }
        }

        public void Attach(SettingsViewModel model)
        {
            if (model == null) throw new ArgumentNullException(nameof(model));
            if (ViewModel != null)
                ViewModel.PropertyChanged -= ViewModel_PropertyChanged;
            DataContext = model;
            model.Delegate = this;
            ApplyNavigationService();
            model.PropertyChanged += ViewModel_PropertyChanged;
            SyncProfileAccentColorButton();
            Bindings?.Update();
        }

        private void ViewModel_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(SettingsViewModel.ProfileAccentColorButtonVisibility))
            {
                SyncProfileAccentColorButton();
            }
        }

        private void SyncProfileAccentColorButton()
        {
            ProfileAccentColorButton.Visibility = ViewModel?.ProfileAccentColorButtonVisibility ?? Visibility.Collapsed;
            UpdateAccountHeaderTitleWidth();
        }

        private void AccountHeaderTitleGrid_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateAccountHeaderTitleWidth();
        }

        private void UpdateAccountHeaderTitleWidth()
        {
            if (AccountHeaderTitleGrid == null || AccountHeaderTitleGrid.ActualWidth <= 0) return;

            var reserved = GetVisibleWidth(Verified)
                + GetVisibleWidth(EmojiStatusButton)
                + GetVisibleWidth(ProfileAccentColorButton)
                + GetVisibleWidth(AccountExpandButton)
                + AccountExpandButton.Margin.Left
                + AccountExpandButton.Margin.Right
                + Title.Margin.Left
                + Title.Margin.Right
                + 2;
            var maxWidth = Math.Max(48, AccountHeaderTitleGrid.ActualWidth - reserved);
            if (Math.Abs(Title.MaxWidth - maxWidth) > 1)
                Title.MaxWidth = maxWidth;
        }

        private static double GetVisibleWidth(FrameworkElement element)
        {
            if (element == null || element.Visibility != Visibility.Visible) return 0;
            if (element.ActualWidth > 0) return element.ActualWidth;
            return double.IsNaN(element.Width) ? 0 : element.Width;
        }
        private void ApplyNavigationService()
        {
            if (ViewModel != null && _masterDetail?.NavigationService != null)
                ViewModel.NavigationService = _masterDetail.NavigationService;
        }

        public void Dispose()
        {
            if (ViewModel != null)
                ViewModel.PropertyChanged -= ViewModel_PropertyChanged;
            //DataContext = null;
            //Bindings?.Update();
            Bindings?.StopTracking();
        }

        private string GetVersion()
        {
            PackageVersion version = Services.SettingsService.GetAppVersion();
            return $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}";
        }

        private MasterDetailView _masterDetail;
        public MasterDetailView MasterDetail
        {
            get
            {
                return _masterDetail;
            }
            set
            {
                _masterDetail = value;
                ApplyNavigationService();
            }
        }

        private void Advanced_Click(object sender, RoutedEventArgs e)
        {
            MasterDetail.NavigationService.Navigate(typeof(SettingsAdvancedPage));
            MasterDetail.NavigationService.GoBackAt(0, false);
        }

        private bool _accountsExpanded;
        private string _accountHeaderAccountName;
        private uint? _accountHeaderPointerId;
        private Windows.Foundation.Point _accountHeaderPressPosition;
        private bool _accountHeaderPressed;
        private Windows.UI.Xaml.Media.Animation.Storyboard _accountHeaderPressStoryboard;

        private void AccountHeader_PointerPressed(object sender, Windows.UI.Xaml.Input.PointerRoutedEventArgs e)
        {
            if (IsAccountHeaderAction(e.OriginalSource as DependencyObject)) return;

            var point = e.GetCurrentPoint(AccountHeader);
            _accountHeaderPointerId = point.PointerId;
            _accountHeaderPressPosition = point.Position;
            _accountHeaderPressed = true;
            AnimateAccountHeaderOpacity(0.78);
        }

        private void AccountHeader_PointerReleased(object sender, Windows.UI.Xaml.Input.PointerRoutedEventArgs e)
        {
            if (!_accountHeaderPressed || !_accountHeaderPointerId.HasValue) return;

            var point = e.GetCurrentPoint(AccountHeader);
            var samePointer = point.PointerId == _accountHeaderPointerId.Value;
            var dx = point.Position.X - _accountHeaderPressPosition.X;
            var dy = point.Position.Y - _accountHeaderPressPosition.Y;
            var isTap = dx * dx + dy * dy <= 576;
            ResetAccountHeaderPress();

            if (samePointer && isTap && !IsAccountHeaderAction(e.OriginalSource as DependencyObject))
            {
                ToggleAccountsExpanded();
                e.Handled = true;
            }
        }

        private void AccountHeader_PointerCanceled(object sender, Windows.UI.Xaml.Input.PointerRoutedEventArgs e)
        {
            ResetAccountHeaderPress();
        }

        private void AccountHeader_PointerCaptureLost(object sender, Windows.UI.Xaml.Input.PointerRoutedEventArgs e)
        {
            ResetAccountHeaderPress();
        }

        private bool IsAccountHeaderAction(DependencyObject source)
        {
            while (source != null && !ReferenceEquals(source, AccountHeader))
            {
                if (source is ButtonBase) return true;
                source = VisualTreeHelper.GetParent(source);
            }

            return false;
        }

        private void ResetAccountHeaderPress()
        {
            _accountHeaderPointerId = null;
            _accountHeaderPressed = false;
            AnimateAccountHeaderOpacity(1);
        }

        private void AnimateAccountHeaderOpacity(double target)
        {
            if (AccountHeader == null) return;
            _accountHeaderPressStoryboard?.Stop();

            var storyboard = new Windows.UI.Xaml.Media.Animation.Storyboard();
            var animation = new Windows.UI.Xaml.Media.Animation.DoubleAnimation
            {
                To = target,
                Duration = TimeSpan.FromMilliseconds(90),
                EnableDependentAnimation = true,
                EasingFunction = new Windows.UI.Xaml.Media.Animation.QuadraticEase
                {
                    EasingMode = Windows.UI.Xaml.Media.Animation.EasingMode.EaseOut
                }
            };
            Windows.UI.Xaml.Media.Animation.Storyboard.SetTarget(animation, AccountHeader);
            Windows.UI.Xaml.Media.Animation.Storyboard.SetTargetProperty(animation, "Opacity");
            storyboard.Children.Add(animation);
            _accountHeaderPressStoryboard = storyboard;
            storyboard.Begin();
        }

        private void ToggleAccountsExpanded()
        {
            _accountsExpanded = !_accountsExpanded;
            UpdateAccountHeaderAutomationName();
            AccountsListCard.Visibility = _accountsExpanded ? Visibility.Visible : Visibility.Collapsed;
            AccountsListBottomSeparator.Visibility = _accountsExpanded ? Visibility.Visible : Visibility.Collapsed;
            AccountsExpandIcon.Glyph = _accountsExpanded ? "\uE70E" : "\uE70D";
            if (_accountsExpanded) PopulateAccountsList();
        }

        private void AccountExpand_Click(object sender, RoutedEventArgs e)
        {
            ToggleAccountsExpanded();
        }

        private void UpdateAccountHeaderAutomationName()
        {
            if (AccountHeader == null) return;
            var action = _accountsExpanded ? Strings.Resources.AccDescrHideAccounts : Strings.Resources.AccDescrShowAccounts;
            AutomationProperties.SetName(AccountExpandButton, string.IsNullOrWhiteSpace(_accountHeaderAccountName)
                ? action
                : _accountHeaderAccountName + ", " + action);
        }
        private void PopulateAccountsList()
        {
            AccountsList.Children.Clear();
            var root = Window.Current?.Content as RootPage;
            if (root == null) return;

            foreach (var session in root.AccountSessions)
            {
                // Sessions with no authenticated user are placeholders for the
                // explicit Add Account row below, not accounts to render here.
                if (session.UserId == 0) continue;

                var user = session.ProtoService.GetUser(session.UserId);
                var row = new Button
                {
                    // This style is supplied by the application-level CommonStyles
                    // dictionary, not by SettingsPage.Resources.
                    Style = Application.Current.Resources["EmptyButtonStyle"] as Style,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    MinHeight = 68,
                    Padding = new Thickness(12, 8, 12, 8),
                    Tag = session
                };
                var layout = new Grid();
                layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52) });
                layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var picture = new ProfilePicture { Width = 44, Height = 44, VerticalAlignment = VerticalAlignment.Center };
                if (user != null) picture.Source = PlaceholderHelper.GetUser(session.ProtoService, user, 44);
                layout.Children.Add(picture);

                var labels = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                labels.Children.Add(new TextBlock
                {
                    Text = user?.GetFullName() ?? session.UserId.ToString(),
                    FontSize = 16,
                    FontWeight = Windows.UI.Text.FontWeights.SemiBold,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Margin = new Thickness(0, 0, 0, 2)
                });
                if (user != null && !string.IsNullOrWhiteSpace(user.PhoneNumber))
                {
                    labels.Children.Add(new TextBlock
                    {
                        Text = PhoneNumber.Format(user.PhoneNumber),
                        Style = Application.Current.Resources["AmugramMobileSecondaryTextStyle"] as Style,
                        TextTrimming = TextTrimming.CharacterEllipsis
                    });
                }
                Grid.SetColumn(labels, 1);
                layout.Children.Add(labels);

                if (session.IsActive)
                {
                    var active = new FontIcon
                    {
                        Glyph = "\uE73E",
                        FontSize = 16,
                        Foreground = (Brush)Application.Current.Resources["SystemControlForegroundAccentBrush"],
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(8, 0, 0, 0)
                    };
                    Grid.SetColumn(active, 2);
                    layout.Children.Add(active);
                }

                row.Content = layout;
                row.Click += AccountRow_Click;
                AccountsList.Children.Add(row);
            }

            var separator = new Rectangle { Fill = (Brush)Application.Current.Resources["AmugramMobileSeparatorBrush"], Height = 1, Margin = new Thickness(12, 0, 12, 0) };
            AccountsList.Children.Add(separator);
            var addRow = new Button
            {
                Style = Application.Current.Resources["EmptyButtonStyle"] as Style,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                MinHeight = 56,
                Padding = new Thickness(0)
            };
            AutomationProperties.SetName(addRow, Strings.Resources.AddAccount);
            var addLayout = new Grid { MinHeight = 56, Padding = new Thickness(12, 0, 12, 0) };
            addLayout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
            addLayout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            addLayout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });

            var addIcon = new FontIcon
            {
                Glyph = "\uE710",
                FontFamily = Application.Current.Resources["SymbolThemeFontFamily"] as FontFamily,
                FontSize = 18,
                Foreground = (Brush)Application.Current.Resources["AmugramMobileTextPrimaryBrush"],
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            addLayout.Children.Add(addIcon);

            var addLabel = new TextBlock
            {
                Text = Strings.Resources.AddAccount,
                FontSize = 16,
                Foreground = (Brush)Application.Current.Resources["AmugramMobileTextPrimaryBrush"],
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(addLabel, 1);
            addLayout.Children.Add(addLabel);

            var addChevron = new FontIcon
            {
                Glyph = "\uE76C",
                FontFamily = Application.Current.Resources["SymbolThemeFontFamily"] as FontFamily,
                FontSize = 12,
                Foreground = (Brush)Application.Current.Resources["AmugramMobileTextSecondaryBrush"],
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(addChevron, 2);
            addLayout.Children.Add(addChevron);

            addRow.Content = addLayout;
            addRow.Click += AddAccount_Click;
            AccountsList.Children.Add(addRow);
        }

        private void AccountRow_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is Amugram.Services.ISessionService session)
            {
                (Window.Current?.Content as RootPage)?.Switch(session);
            }
        }

        private void AddAccount_Click(object sender, RoutedEventArgs e)
        {
            (Window.Current?.Content as RootPage)?.Create();
        }

        private void Phone_Click(object sender, RoutedEventArgs e)
        {
            MasterDetail.NavigationService.Navigate(typeof(SettingsPhoneIntroPage));
            MasterDetail.NavigationService.GoBackAt(0, false);
        }

        private void Username_Click(object sender, RoutedEventArgs e)
        {
            MasterDetail.NavigationService.Navigate(typeof(SettingsUsernamePage));
            MasterDetail.NavigationService.GoBackAt(0, false);
        }

        public async void EditName_Click(object sender, RoutedEventArgs e)
        {
            var chat = ViewModel.Chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypePrivate privata)
            {
                var user = ViewModel.ProtoService.GetUser(privata.UserId);
                if (user == null)
                {
                    return;
                }

                var dialog = new EditUserNamePopup(user.FirstName, user.LastName);

                var confirm = await dialog.ShowQueuedAsync();
                if (confirm == ContentDialogResult.Primary)
                {
                    ViewModel.ProtoService.Send(new SetName(dialog.FirstName, dialog.LastName));
                }
            }
        }

        private async void About_Click(object sender, RoutedEventArgs e)
        {
            var chat = ViewModel.Chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypePrivate privata)
            {
                var user = ViewModel.ProtoService.GetUserFull(privata.UserId);
                if (user == null)
                {
                    return;
                }

                var dialog = new EditYourAboutPopup(user.Bio.Text);

                var confirm = await dialog.ShowQueuedAsync();
                if (confirm == ContentDialogResult.Primary)
                {
                    ViewModel.ProtoService.Send(new SetBio(dialog.About));
                }
            }
        }

        private void Privacy_Click(object sender, RoutedEventArgs e)
        {
            MasterDetail.NavigationService.Navigate(typeof(SettingsPrivacyAndSecurityPage));
            MasterDetail.NavigationService.GoBackAt(0, false);
        }

        //private void Stickers_Click(object sender, RoutedEventArgs e)
        //{
        //    MasterDetail.NavigationService.Navigate(typeof(SettingsStickersPage));
        //    MasterDetail.NavigationService.GoBackAt(0, false);
        //}

        private void Data_Click(object sender, RoutedEventArgs e)
        {
            MasterDetail.NavigationService.Navigate(typeof(SettingsDataAndStoragePage));
            MasterDetail.NavigationService.GoBackAt(0, false);
        }

        private void Folders_Click(object sender, RoutedEventArgs e)
        {
            MasterDetail.NavigationService.Navigate(typeof(FoldersPage));
            MasterDetail.NavigationService.GoBackAt(0, false);
        }

        private void Notifications_Click(object sender, RoutedEventArgs e)
        {
            MasterDetail.NavigationService.Navigate(typeof(SettingsNotificationsPage));
            MasterDetail.NavigationService.GoBackAt(0, false);
        }

        private void Appearance_Click(object sender, RoutedEventArgs e)
        {
            MasterDetail.NavigationService.Navigate(typeof(SettingsAppearancePage));
            MasterDetail.NavigationService.GoBackAt(0, false);
        }

        private void Devices_Click(object sender, RoutedEventArgs e)
        {
            MasterDetail.NavigationService.Navigate(typeof(SettingsSessionsPage));
            MasterDetail.NavigationService.GoBackAt(0, false);
        }

        private void Language_Click(object sender, RoutedEventArgs e)
        {
            MasterDetail.NavigationService.Navigate(typeof(SettingsLanguagePage));
            MasterDetail.NavigationService.GoBackAt(0, false);
        }

        private void Questions_Click(object sender, RoutedEventArgs e)
        {
            MasterDetail.NavigationService.NavigateToInstant(Strings.Resources.TelegramFaqUrl);
            MasterDetail.NavigationService.GoBackAt(0, false);
        }

        private void PrivacyPolicy_Click(object sender, RoutedEventArgs e)
        {
            MasterDetail.NavigationService.NavigateToInstant(Strings.Resources.PrivacyPolicyUrl);
            MasterDetail.NavigationService.GoBackAt(0, false);
        }

        public async void EditPhoto_Click(object sender, RoutedEventArgs e)
        {
            try {
                var picker = new FileOpenPicker();
                picker.ViewMode = PickerViewMode.Thumbnail;
                picker.SuggestedStartLocation = PickerLocationId.PicturesLibrary;
                picker.FileTypeFilter.AddRange(Constants.MediaTypes);

                var media = await picker.PickSingleMediaAsync();
                if (media != null)
                {
                    var dialog = new EditMediaPopup(media, ImageCropperMask.Ellipse);

                    var confirm = await dialog.ShowAsync();
                    if (confirm == ContentDialogResult.Primary)
                    {
                        ViewModel.EditPhotoCommand.Execute(media);
                    }
                }
            } catch { }
        }

        private async void EditCamera_Click(object sender, RoutedEventArgs e)
        {
            var capture = new CameraCaptureUI();
            capture.VideoSettings.AllowTrimming = true;
            capture.VideoSettings.Format = CameraCaptureUIVideoFormat.Mp4;
            capture.VideoSettings.MaxResolution = CameraCaptureUIMaxVideoResolution.StandardDefinition;
            capture.VideoSettings.MaxDurationInSeconds = 9f;
            capture.PhotoSettings.AllowCropping = true;
            capture.PhotoSettings.Format = CameraCaptureUIPhotoFormat.Jpeg;
            capture.PhotoSettings.MaxResolution = CameraCaptureUIMaxPhotoResolution.HighestAvailable;

            var file = await capture.CaptureFileAsync(CameraCaptureUIMode.PhotoOrVideo);
            if (file != null)
            {
                var media = await StorageMedia.CreateAsync(file);
                var dialog = new EditMediaPopup(media, ImageCropperMask.Ellipse);

                var confirm = await dialog.ShowAsync();
                if (confirm == ContentDialogResult.Primary)
                {
                    ViewModel.EditPhotoCommand.Execute(media);
                }
            }
        }

        #region Binding

        public void UpdateUser(Chat chat, User user, bool secret)
        {
            Photo.Source = PlaceholderHelper.GetUser(ViewModel.ProtoService, user, 48);
            _accountHeaderAccountName = user.GetFullName();
            CustomEmojiInlineHelper.UpdateNameStatus(ViewModel.ProtoService, user, Title, _accountHeaderAccountName, 14);
            UpdateAccountHeaderAutomationName();

            var username = user.GetActiveUsername();
            var hasUsername = !string.IsNullOrWhiteSpace(username);
            AccountDetails.Text = hasUsername ? "@" + username : string.Empty;
            AccountDetails.Visibility = hasUsername ? Visibility.Visible : Visibility.Collapsed;
            Grid.SetRow(Subtitle, hasUsername ? 2 : 1);
            Subtitle.Margin = hasUsername ? new Thickness(0) : new Thickness(0, -12, 0, 0);

            var statusEmojiId = CustomEmojiInlineHelper.GetEmojiStatusCustomEmojiId(user);
            EmojiStatusButton.Visibility = user.IsPremium || statusEmojiId != 0
                ? Visibility.Visible
                : Visibility.Collapsed;
            EmojiStatusPlaceholder.Visibility = statusEmojiId == 0 ? Visibility.Visible : Visibility.Collapsed;
            CustomEmojiInlineHelper.UpdateEmojiStatus(ViewModel.ProtoService, user, EmojiStatusIcon, 20);

            Verified.Visibility = (user.VerificationStatus?.IsVerified == true) ? Visibility.Visible : Visibility.Collapsed;
            UpdateAccountHeaderTitleWidth();

        }

        public void UpdateUserFullInfo(Chat chat, User user, UserFullInfo fullInfo, bool secret, bool accessToken)
        {
        }

        public void UpdateUserStatus(Chat chat, User user)
        {
        }

        public void UpdateChat(Chat chat)
        {
        }

        private async void ModernBusiness_Click(object sender, RoutedEventArgs e)
        {
            try { await new BusinessSettingsPopup(ViewModel.ProtoService).ShowQueuedAsync(MasterDetail.NavigationService); }
            catch (Exception ex) { await MessagePopup.ShowAsync(ex.Message, "Ошибка", Strings.Resources.OK); }
        }

        private async void ModernStories_Click(object sender, RoutedEventArgs e)
        {
            try { if (ViewModel.Chat != null) await new ProfileStoriesGrid(ViewModel.ProtoService, ViewModel.Chat.Id, true).ShowQueuedAsync(MasterDetail.NavigationService); }
            catch (Exception ex) { await MessagePopup.ShowAsync(ex.Message, "Ошибка", Strings.Resources.OK); }
        }

        private void ModernProfile_Click(object sender, RoutedEventArgs e)
        {
            var userId = ViewModel?.ProtoService?.Options?.MyId ?? 0;
            if (userId != 0)
            {
                MasterDetail.NavigationService.Navigate(typeof(ProfilePage), userId);
            }
        }

        private async void EmojiStatus_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new ProfileEmojiStatusPopup(ViewModel);
            await dialog.ShowQueuedAsync();
            if (dialog.WasApplied)
            {
                await ViewModel.RefreshAccountAsync();
            }
        }

        private async void ProfileAccentColor_Click(object sender, RoutedEventArgs e)
        {
            if (ViewModel?.CanSetProfileAccentColors != true)
            {
                return;
            }

            var dialog = new ProfileAccentColorDialog(ViewModel);
            await dialog.ShowQueuedAsync();
            if (dialog.WasApplied)
            {
                await ViewModel.RefreshAccountAsync();
            }
        }

        private void PowerSaving_Click(object sender, RoutedEventArgs e)
        {
            MasterDetail.NavigationService.Navigate(typeof(Desktop.DesktopPowerSavingPage));
            MasterDetail.NavigationService.GoBackAt(0, false);
        }
        private void Features_Click(object sender, RoutedEventArgs e)
        {
            MasterDetail.NavigationService.NavigateToInstant("https://telegram.org/blog");
            MasterDetail.NavigationService.GoBackAt(0, false);
        }

        public void UpdateChatTitle(Chat chat)
        {
        }

        public void UpdateChatPhoto(Chat chat)
        {
        }



        public void UpdateFile(File file)
        {
            var chat = ViewModel.Chat;
            if (chat == null)
            {
                return;
            }

            var user = ViewModel.CacheService.GetUser(chat);
            if (user == null)
            {
                return;
            }

            if (user.UpdateFile(file))
            {
                Photo.SetChat(ViewModel.ProtoService, chat, 48);
            }
        }

        #endregion

        private int _advanced;

        private void Diagnostics_Click(object sender, RoutedEventArgs e)
        {
            _advanced++;

            if (_advanced >= 10)
            {
                _advanced = 0;

                MasterDetail.NavigationService.Navigate(typeof(DiagnosticsPage));
            }
        }

        private sealed class ProfileAccentColorDialog : ContentDialog
        {
            private readonly SettingsViewModel _viewModel;
            private readonly Grid _palette;
            private readonly TextBlock _error;
            private readonly List<Button> _swatches = new List<Button>();
            private bool _busy;

            public bool WasApplied { get; private set; }

            public ProfileAccentColorDialog(SettingsViewModel viewModel)
            {
                _viewModel = viewModel;
                Title = Strings.Resources.SelectColorTitle;
                PrimaryButtonText = Strings.Resources.Cancel;
                DefaultButton = ContentDialogButton.Primary;
                MaxWidth = 480;

                var content = new StackPanel { Spacing = 8 };
                _error = new TextBlock
                {
                    Visibility = Visibility.Collapsed,
                    TextWrapping = TextWrapping.Wrap
                };
                content.Children.Add(_error);

                _palette = new Grid { HorizontalAlignment = HorizontalAlignment.Center };
                var scroll = new ScrollViewer
                {
                    Content = _palette,
                    MaxHeight = 320,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    HorizontalScrollMode = ScrollMode.Disabled,
                    VerticalScrollMode = ScrollMode.Auto
                };
                content.Children.Add(scroll);
                Content = content;

                PopulatePalette();
            }

            private void PopulatePalette()
            {
                const int columns = 5;
                const double cellSize = 52;
                var colors = _viewModel.ProtoService.GetAvailableProfileAccentColors();
                var user = _viewModel.ProtoService.GetUser(_viewModel.ProtoService.Options.MyId);
                var currentColorId = user?.ProfileAccentColorId ?? -1;

                for (var column = 0; column < columns; column++)
                {
                    _palette.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(cellSize) });
                }

                var rowCount = (colors.Count + columns - 1) / columns;
                for (var row = 0; row < rowCount; row++)
                {
                    _palette.RowDefinitions.Add(new RowDefinition { Height = new GridLength(cellSize) });
                }

                for (var index = 0; index < colors.Count; index++)
                {
                    var accent = colors[index];
                    var themedColors = ActualTheme == ElementTheme.Dark ? accent.DarkThemeColors : accent.LightThemeColors;
                    var paletteColors = themedColors?.PaletteColors;
                    if (paletteColors == null || paletteColors.Count == 0)
                    {
                        continue;
                    }

                    var swatch = new Ellipse
                    {
                        Width = 28,
                        Height = 28,
                        Fill = CreateBrush(paletteColors),
                        Stroke = new SolidColorBrush(Colors.White),
                        StrokeThickness = 1
                    };
                    var button = new Button
                    {
                        Width = 48,
                        Height = 48,
                        Padding = new Thickness(0),
                        Margin = new Thickness(2),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        BorderThickness = new Thickness(accent.Id == currentColorId ? 2 : 1),
                        Content = swatch,
                        IsEnabled = true
                    };
                    AutomationProperties.SetName(button, Strings.Resources.SelectColor);
                    button.Click += async (sender, args) => await ApplyAsync(accent.Id);
                    _swatches.Add(button);
                    _palette.Children.Add(button);
                    Grid.SetColumn(button, index % columns);
                    Grid.SetRow(button, index / columns);
                }

                if (_swatches.Count == 0)
                {
                    ShowError(Strings.Resources.ErrorOccurred);
                }
            }

            private static Brush CreateBrush(IList<int> paletteColors)
            {
                if (paletteColors.Count == 1)
                {
                    return new SolidColorBrush(ToColor(paletteColors[0]));
                }

                var brush = new LinearGradientBrush
                {
                    StartPoint = new Windows.Foundation.Point(0, 0),
                    EndPoint = new Windows.Foundation.Point(1, 1)
                };
                var count = Math.Min(2, paletteColors.Count);
                for (var index = 0; index < count; index++)
                {
                    brush.GradientStops.Add(new GradientStop
                    {
                        Color = ToColor(paletteColors[index]),
                        Offset = index / (double)(count - 1)
                    });
                }

                return brush;
            }

            private static Color ToColor(int rgb)
            {
                return Color.FromArgb(255, (byte)((rgb & 0x00ff0000) >> 16), (byte)((rgb & 0x0000ff00) >> 8), (byte)(rgb & 0x000000ff));
            }

            private async Task ApplyAsync(int colorId)
            {
                if (_busy)
                {
                    return;
                }

                _busy = true;
                _error.Visibility = Visibility.Collapsed;
                foreach (var swatch in _swatches)
                {
                    swatch.IsEnabled = false;
                }

                try
                {
                    var response = await _viewModel.SetProfileAccentColorAsync(colorId);
                    if (response is Ok)
                    {
                        WasApplied = true;
                        Hide();
                        return;
                    }

                    var error = response as Error;
                    ShowError(string.IsNullOrWhiteSpace(error?.Message) ? Strings.Resources.ErrorOccurred : error.Message);
                }
                catch (Exception ex)
                {
                    ShowError(string.IsNullOrWhiteSpace(ex.Message) ? Strings.Resources.ErrorOccurred : ex.Message);
                }
                finally
                {
                    _busy = false;
                    if (!WasApplied)
                    {
                        foreach (var swatch in _swatches)
                        {
                            swatch.IsEnabled = true;
                        }
                    }
                }
            }

            private void ShowError(string message)
            {
                _error.Text = message;
                _error.Visibility = Visibility.Visible;
            }
        }
    }
}
