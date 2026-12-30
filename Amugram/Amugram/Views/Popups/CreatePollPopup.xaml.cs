using LinqToVisualTree;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Entities;
using Amugram.Navigation;
using Amugram.Services;
using Amugram.Services.Factories;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace Amugram.Views.Popups
{
    public sealed partial class CreatePollPopup : ContentPopup
    {
        private const int MAXIMUM_OPTIONS = 10;
        private readonly IMessageFactory _messageFactory;
        private readonly bool _isChannel;
        private readonly HashSet<string> _selectedPollCountryCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<PollOptionViewModel, int> _pollMediaGenerations = new Dictionary<PollOptionViewModel, int>();
        private readonly HashSet<PollOptionViewModel> _pendingPollMedia = new HashSet<PollOptionViewModel>();
        private readonly Dictionary<PollOptionViewModel, Windows.Foundation.IAsyncOperation<StorageFile>> _pollMediaPickerOperations = new Dictionary<PollOptionViewModel, Windows.Foundation.IAsyncOperation<StorageFile>>();
        private readonly Dictionary<PollOptionViewModel, StorageFile> _pollMediaTemporaryFiles = new Dictionary<PollOptionViewModel, StorageFile>();
        private bool _pollPopupClosed;
        private bool _updatingPollCountrySelection;
        private int _maximumPollCountries;

        public CreatePollPopup(bool forceQuiz, bool forceRegular, bool forceAnonymous, IMessageFactory messageFactory)
        {
            _messageFactory = messageFactory ?? throw new ArgumentNullException(nameof(messageFactory));
            // SendPollAsync passes true only for channel chats; channels force anonymous polls.
            _isChannel = forceAnonymous;
            PollMedia = new PollOptionViewModel(false, false, option => option.SetMedia(null, null));
            ExplanationMedia = new PollOptionViewModel(false, false, option => option.SetMedia(null, null));

            InitializeComponent();

            PollCountryOptions = new ObservableCollection<PollCountryOption>();
            PollCountryList.ItemsSource = PollCountryOptions;
            RestrictPollCountries.Header = Strings.Resources.PollCountryRestriction;
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(RestrictPollCountries, Strings.Resources.PollCountryRestriction);
            Windows.UI.Xaml.Automation.AutomationProperties.SetHelpText(RestrictPollCountries, Strings.Resources.PollCountryRestrictionHelp);
            PollCountryPickerButton.Content = Strings.Resources.PollCountryChoose;
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(PollCountryPickerButton, Strings.Resources.PollCountryChoose);
            PollCountrySearch.PlaceholderText = Strings.Resources.PollCountrySearch;
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(PollCountrySearch, Strings.Resources.PollCountrySearch);

            Closed += ContentDialog_Closed;

            PollMediaButton.Tag = PollMedia;
            ExplanationMediaButton.Tag = ExplanationMedia;

            Title = Strings.Resources.NewPoll;
            PrimaryButtonText = Strings.Resources.OK;
            SecondaryButtonText = Strings.Resources.Cancel;

            Items = new ObservableCollection<PollOptionViewModel>();
            Items.CollectionChanged += Items_CollectionChanged;
            Items.Add(new PollOptionViewModel(forceQuiz, false, option => Remove_Click(option), true));

            if (_isChannel)
            {
                LoadPollCountryLimit();
            }

            if (forceQuiz)
            {
                Quiz.IsOn = true;
                Quiz.Visibility = Visibility.Collapsed;
                Multiple.Visibility = Visibility.Collapsed;
            }
            else if (forceRegular)
            {
                Quiz.IsOn = false;
                Quiz.Visibility = Visibility.Collapsed;
                Settings.Footer = string.Empty;
            }

            if (forceAnonymous)
            {
                Anonymous.IsOn = true;
                Anonymous.Visibility = Visibility.Collapsed;
            }
            else
            {
                Anonymous.IsOn = true;
                Anonymous.Visibility = Visibility.Visible;
            }
        }

        public string Question
        {
            get
            {
                return QuestionText.Text.Format();
            }
        }

        public IList<string> Options
        {
            get
            {
                return Items.Where(HasOptionText).Select(x => x.Text.Format()).ToList();
            }
        }

        public bool IsAnonymous
        {
            get
            {
                return Anonymous.IsOn;
            }
        }

        public bool AllowsMultipleAnswers => Multiple.IsOn;

        public InputMessagePoll CreateInput()
        {
            var inputOptions = Items
                .Where(HasOptionText)
                .Select(x => new InputPollOption(new FormattedText(x.Text, new List<TextEntity>()), x.Media))
                .ToList();
            var input = Amugram.Common.TdExtensions.CreateLegacyInputMessagePoll(Question, Options, IsAnonymous, AllowsMultipleAnswers, Type, 0, 0, false, inputOptions);
            input.Description = PollDescription.GetFormattedText();
            input.Media = PollMedia.Media;
            if (input.Type is InputPollTypeQuiz quiz)
            {
                quiz.ExplanationMedia = ExplanationMedia.Media;
            }
            input.OpenPeriod = (AutoClose.SelectedItem as ComboBoxItem)?.Tag is string seconds ? int.Parse(seconds) : 0;
            input.AllowsRevoting = !Quiz.IsOn && Revoting.IsOn;
            input.MembersOnly = MembersOnly.IsOn;
            input.ShuffleOptions = Shuffle.IsOn;
            input.HideResultsUntilCloses = HideResults.IsOn;
            input.CountryCodes = PollCountrySelection.CreateCountryCodeList(
                _isChannel,
                RestrictPollCountries.IsOn,
                _selectedPollCountryCodes,
                _maximumPollCountries);
            if (input.Type is InputPollTypeRegular regular) regular.AllowAddingOptions = AddingOptions.IsOn;
            return input;
        }

        private async void LoadPollCountryLimit()
        {
            try
            {
                var service = TLContainer.Current.Resolve<IProtoService>();
                if (service == null)
                {
                    return;
                }

                var response = await service.SendAsync(new GetOption("poll_country_count_max")) as OptionValueInteger;
                if (_pollPopupClosed || response == null)
                {
                    return;
                }

                _maximumPollCountries = PollCountrySelection.NormalizeLimit(response.Value, Country.Countries.Count);
                if (_maximumPollCountries > 0)
                {
                    CountryRestrictionPanel.Visibility = Visibility.Visible;
                    RefreshPollCountryOptions();
                    UpdatePollCountrySelectionStatus();
                }
            }
            catch
            {
                // Keep the country-only option unavailable when TDLib can't provide its limit.
            }
        }

        private void RestrictPollCountries_Toggled(object sender, RoutedEventArgs e)
        {
            PollCountryPickerButton.Visibility = RestrictPollCountries.IsOn ? Visibility.Visible : Visibility.Collapsed;
            if (!RestrictPollCountries.IsOn)
            {
                PollCountryPicker.Visibility = Visibility.Collapsed;
            }
        }

        private void PollCountryPicker_Click(object sender, RoutedEventArgs e)
        {
            var open = PollCountryPicker.Visibility != Visibility.Visible;
            PollCountryPicker.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            if (open)
            {
                PollCountrySearch.Focus(FocusState.Programmatic);
            }
        }

        private void PollCountrySearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            RefreshPollCountryOptions();
        }

        private void PollCountry_Checked(object sender, RoutedEventArgs e)
        {
            UpdatePollCountrySelection(sender as CheckBox, true);
        }

        private void PollCountry_Unchecked(object sender, RoutedEventArgs e)
        {
            UpdatePollCountrySelection(sender as CheckBox, false);
        }

        private void UpdatePollCountrySelection(CheckBox checkBox, bool selected)
        {
            if (_updatingPollCountrySelection || checkBox == null)
            {
                return;
            }

            var code = checkBox.Tag as string;
            if (string.IsNullOrWhiteSpace(code)) return;

            if (selected)
            {
                _selectedPollCountryCodes.Add(code);
                if (_selectedPollCountryCodes.Count > _maximumPollCountries)
                {
                    _selectedPollCountryCodes.Remove(code);
                    _updatingPollCountrySelection = true;
                    checkBox.IsChecked = false;
                    _updatingPollCountrySelection = false;
                    PollCountrySelectionStatus.Text = string.Format(Strings.Resources.PollCountryLimitReached, _maximumPollCountries);
                    return;
                }
            }
            else
            {
                _selectedPollCountryCodes.Remove(code);
            }

            UpdatePollCountrySelectionStatus();
        }

        private void RefreshPollCountryOptions()
        {
            var query = PollCountrySearch.Text?.Trim();
            var countries = Country.Countries
                .Where(x => string.IsNullOrEmpty(query) || x.DisplayName.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0)
                .OrderBy(x => x.DisplayName, StringComparer.CurrentCultureIgnoreCase);

            PollCountryOptions.Clear();
            foreach (var country in countries)
            {
                PollCountryOptions.Add(new PollCountryOption(country.Code, country.DisplayName, _selectedPollCountryCodes.Contains(country.Code)));
            }
        }

        private void UpdatePollCountrySelectionStatus()
        {
            PollCountrySelectionStatus.Text = string.Format(
                Strings.Resources.PollCountrySelectionCount,
                _selectedPollCountryCodes.Count,
                _maximumPollCountries);
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(PollCountrySelectionStatus, PollCountrySelectionStatus.Text);
            PollCountryPickerButton.Content = string.Format(
                Strings.Resources.PollCountryChoose,
                _selectedPollCountryCodes.Count,
                _maximumPollCountries);
        }

        public PollType Type
        {
            get
            {
                if (Quiz.IsOn)
                {
                    var options = Items.Where(HasOptionText).ToList();
                    var correctOption = options.FindIndex(x => x.IsChecked);
                    return new PollTypeQuiz(correctOption >= 0 ? new[] { correctOption } : new int[0], QuizExplanation.GetFormattedText(), null);
                }

                return new PollTypeRegular();
            }
        }

        private void Items_CollectionChanged(object sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            RefreshOptionsFooter();
            UpdatePrimaryButton();
        }

        private void RefreshOptionsFooter()
        {
            if (MAXIMUM_OPTIONS - Items.Count <= 0)
            {
                Add.Visibility = Visibility.Collapsed;
                OptionsPanel.Footer = Strings.Resources.AddAnOptionInfoMax;
            }
            else
            {
                Add.Visibility = Visibility.Visible;
                OptionsPanel.Footer = string.Format(Strings.Resources.AddAnOptionInfo, Locale.Declension("Option", MAXIMUM_OPTIONS - Items.Count));
            }
        }

        private void UpdatePrimaryButton()
        {
            var condition = !string.IsNullOrWhiteSpace(Question);
            condition = condition && Items.Count(HasOptionText) >= 2;

            if (Quiz.IsOn)
            {
                condition = condition && Items.Any(x => x.IsChecked && HasOptionText(x));
            }

            IsPrimaryButtonEnabled = condition;
        }

        private static bool HasOptionText(PollOptionViewModel option)
        {
            return option != null && !string.IsNullOrWhiteSpace(option.Text);
        }

        public ObservableCollection<PollOptionViewModel> Items { get; private set; }
        public ObservableCollection<PollCountryOption> PollCountryOptions { get; private set; }
        public PollOptionViewModel PollMedia { get; private set; }
        public PollOptionViewModel ExplanationMedia { get; private set; }

        private void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
        {
            if (_pendingPollMedia.Count > 0)
            {
                args.Cancel = true;
                return;
            }
            var optionWithoutText = Items.FirstOrDefault(x => x.Media != null && string.IsNullOrWhiteSpace(x.Text));
            if (optionWithoutText != null)
            {
                args.Cancel = true;
                OptionsPanel.Footer = LocaleService.Current.GetString("Additional.PollOptionMediaNeedsText");
                Focus(Items.IndexOf(optionWithoutText));
            }
        }

        private void ContentDialog_SecondaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
        {
        }

        private void Add_Click(object sender, RoutedEventArgs e)
        {
            if (Items.Count < MAXIMUM_OPTIONS)
            {
                Items.Add(new PollOptionViewModel(Quiz.IsOn, true, option => Remove_Click(option), true));
            }
        }

        private async void Remove_Click(PollOptionViewModel option)
        {
            InvalidatePollMediaSelection(option);
            Items.Remove(option);
            Focus(Items.Count - 1);
            await DeleteOwnedPollMediaFileAsync(option);
        }

        private void Question_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!Items.Any(x => x.Media != null && string.IsNullOrWhiteSpace(x.Text)))
            {
                RefreshOptionsFooter();
            }

            UpdatePrimaryButton();
        }

        private void Option_Checked(object sender, RoutedEventArgs e)
        {
            if (sender is CheckBox check && check.DataContext is PollOptionViewModel option)
            {
                foreach (var item in Items)
                {
                    item.IsChecked = item == option;
                }
            }

            UpdatePrimaryButton();
        }

        private void Option_Unchecked(object sender, RoutedEventArgs e)
        {
            UpdatePrimaryButton();
        }

        private void Option_Loaded(object sender, RoutedEventArgs e)
        {
            if (sender is TextBox text && text.DataContext is PollOptionViewModel option && option.FocusOnLoaded)
            {
                option.FocusOnLoaded = false;
                text.Focus(FocusState.Keyboard);
            }
        }

        private void Option_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == Windows.System.VirtualKey.Enter && sender is TextBox text && text.DataContext is PollOptionViewModel option)
            {
                var index = Items.IndexOf(option);
                if (index < Items.Count - 1)
                {
                    Focus(index + 1);
                }
                else
                {
                    Add_Click(null, null);
                }
            }
        }

        private void Focus(int option)
        {
            var container = Presenter.ContainerFromIndex(option) as ContentPresenter;
            if (container == null)
            {
                return;
            }

            var inner = container.Descendants<TextBox>().FirstOrDefault() as TextBox;
            if (inner == null)
            {
                return;
            }

            inner.Focus(FocusState.Keyboard);
        }

        private void Multiple_Toggled(object sender, RoutedEventArgs e)
        {

        }

        private void Quiz_Toggled(object sender, RoutedEventArgs e)
        {
            Multiple.IsEnabled = !Quiz.IsOn;
            if (Revoting != null) Revoting.IsEnabled = !Quiz.IsOn;
            if (AddingOptions != null) AddingOptions.IsEnabled = !Quiz.IsOn;
            QuizSettings.Visibility = Quiz.IsOn ? Visibility.Visible : Visibility.Collapsed;

            if (Quiz.IsOn)
            {
                Multiple.IsOn = false;
            }

            foreach (var item in Items)
            {
                item.IsChecked = false;
                item.IsQuiz = Quiz.IsOn;
            }

            UpdatePrimaryButton();
        }

        private async void OptionMedia_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is Button button) || !(button.DataContext is PollOptionViewModel option))
            {
                return;
            }

            ShowPollMediaMenu(button, option, true);
        }

        private void BodyMedia_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            var media = button?.Tag as PollOptionViewModel;
            if (button == null || media == null)
            {
                return;
            }

            ShowPollMediaMenu(button, media, false);
        }

        private void ShowPollMediaMenu(Button button, PollOptionViewModel media, bool refreshOptionsFooter)
        {
            var flyout = new MenuFlyout();
            var photo = new MenuFlyoutItem { Text = Strings.Resources.AttachPhoto };
            photo.Click += async (s, args) => await PickPollPhotoAsync(media, refreshOptionsFooter);
            flyout.Items.Add(photo);

            var video = new MenuFlyoutItem { Text = Strings.Resources.AttachVideo };
            video.Click += async (s, args) => await PickPollVideoAsync(media, refreshOptionsFooter);
            flyout.Items.Add(video);

            var animation = new MenuFlyoutItem { Text = Strings.Resources.AttachGif };
            animation.Click += async (s, args) => await PickPollAnimationAsync(media);
            flyout.Items.Add(animation);

            if (refreshOptionsFooter)
            {
                var link = new MenuFlyoutItem
                {
                    Text = media.Media is InputPollMediaLink
                        ? Strings.Resources.PollOptionEditLink
                        : Strings.Resources.PollOptionAddLink
                };
                link.Click += (s, args) => ShowPollOptionLinkEditor(button, media);
                flyout.Items.Add(link);

            }

            if (media.Media != null)
            {
                flyout.Items.Add(new MenuFlyoutSeparator());
                var remove = new MenuFlyoutItem { Text = Strings.Resources.Delete };
                remove.Click += async (s, args) =>
                {
                    InvalidatePollMediaSelection(media);
                    media.SetMedia(null, null);
                    await DeleteOwnedPollMediaFileAsync(media);
                    if (_pollPopupClosed)
                    {
                        return;
                    }

                    if (refreshOptionsFooter)
                    {
                        RefreshOptionsFooter();
                    }
                    else
                    {
                        ClearBodyMediaError(media);
                    }
                };
                flyout.Items.Add(remove);
            }

            flyout.ShowAt(button);
        }

        private void ShowPollOptionLinkEditor(Button anchor, PollOptionViewModel target)
        {
            if (anchor == null || target == null)
            {
                return;
            }

            var existing = target.Media as InputPollMediaLink;
            var input = new TextBox
            {
                Header = Strings.Resources.PollOptionLinkHeader,
                PlaceholderText = Strings.Resources.PollOptionLinkPlaceholder,
                Text = existing?.Url ?? string.Empty,
                AcceptsReturn = false,
                MinHeight = 48
            };
            var inputScope = new InputScope();
            inputScope.Names.Add(new InputScopeName { NameValue = InputScopeNameValue.Url });
            input.InputScope = inputScope;

            var error = new TextBlock
            {
                Text = Strings.Resources.PollOptionLinkInvalid,
                TextWrapping = TextWrapping.Wrap,
                Visibility = Visibility.Collapsed,
                Margin = new Thickness(0, 4, 0, 4)
            };
            input.TextChanged += (s, args) => error.Visibility = Visibility.Collapsed;
            var save = new Button
            {
                Content = Strings.Resources.OK,
                MinHeight = 48,
                MinWidth = 96,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            var cancel = new Button
            {
                Content = Strings.Resources.Cancel,
                MinHeight = 48,
                MinWidth = 96,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            var content = new StackPanel
            {
                Width = 300,
                Margin = new Thickness(12)
            };
            content.Children.Add(input);
            content.Children.Add(error);
            content.Children.Add(save);
            content.Children.Add(cancel);

            var flyout = new Flyout { Content = content };
            flyout.Opened += (s, args) => input.Focus(FocusState.Programmatic);
            save.Click += (s, args) =>
            {
                var media = CreatePollOptionLink(input.Text);
                if (media == null)
                {
                    error.Visibility = Visibility.Visible;
                    return;
                }

                InvalidatePollMediaSelection(target);
                target.SetMedia(media, null);
                RefreshOptionsFooter();
                flyout.Hide();
            };
            cancel.Click += (s, args) => flyout.Hide();
            flyout.ShowAt(anchor);
        }

        internal static Uri ParsePollOptionLinkUri(string value)
        {
            Uri uri;
            if (string.IsNullOrWhiteSpace(value) || !Uri.TryCreate(value.Trim(), UriKind.Absolute, out uri))
            {
                return null;
            }

            if ((!string.Equals(uri.Scheme, "http", StringComparison.OrdinalIgnoreCase) &&
                 !string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase)) ||
                string.IsNullOrWhiteSpace(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo))
            {
                return null;
            }

            return uri;
        }

        internal static InputPollMediaLink CreatePollOptionLink(string value)
        {
            var uri = ParsePollOptionLinkUri(value);
            return uri == null ? null : new InputPollMediaLink(uri.AbsoluteUri);
        }

        private async Task PickPollPhotoAsync(PollOptionViewModel target, bool refreshOptionsFooter)
        {
            var generation = BeginPollMediaSelection(target);
            if (generation == 0)
            {
                return;
            }

            StorageFile temporaryFile = null;
            Windows.Foundation.IAsyncOperation<StorageFile> pickerOperation = null;
            var retained = false;
            try
            {
                var picker = new FileOpenPicker
                {
                    ViewMode = PickerViewMode.Thumbnail,
                    SuggestedStartLocation = PickerLocationId.PicturesLibrary
                };
                foreach (var extension in new[] { ".jpg", ".jpeg", ".png" })
                {
                    picker.FileTypeFilter.Add(extension);
                }

                pickerOperation = picker.PickSingleFileAsync();
                TrackPollMediaPickerOperation(target, generation, pickerOperation);
                var selected = await pickerOperation;
                if (!IsPollMediaSelectionCurrent(target, generation) || selected == null)
                {
                    return;
                }

                temporaryFile = await CopyPollMediaFileAsync(selected);
                if (!IsPollMediaSelectionCurrent(target, generation))
                {
                    return;
                }

                var media = await _messageFactory.CreatePhotoAsync(temporaryFile, false);
                if (!IsPollMediaSelectionCurrent(target, generation))
                {
                    return;
                }

                var content = media?.Delegate?.Invoke(media.InputFile, null) as InputMessagePhoto;
                if (content?.Photo == null)
                {
                    if (IsPollMediaSelectionCurrent(target, generation))
                    {
                        ShowUnsupportedPollMediaError(target, refreshOptionsFooter, "Additional.PollOptionUnsupportedPhoto");
                    }
                    return;
                }

                var preview = new BitmapImage
                {
                    DecodePixelWidth = 72,
                    DecodePixelHeight = 72,
                    DecodePixelType = DecodePixelType.Logical
                };
                using (var stream = await temporaryFile.OpenReadAsync())
                {
                    if (!IsPollMediaSelectionCurrent(target, generation))
                    {
                        return;
                    }

                    await preview.SetSourceAsync(stream);
                }

                if (!IsPollMediaSelectionCurrent(target, generation))
                {
                    return;
                }

                target.SetMedia(new InputPollMediaPhoto(content.Photo), preview);
                var previousFile = TrackPollMediaFile(target, temporaryFile);
                retained = true;
                if (previousFile != null)
                {
                    await DeleteTemporaryMediaFileAsync(previousFile);
                }

                if (!IsPollMediaSelectionCurrent(target, generation))
                {
                    return;
                }

                if (refreshOptionsFooter)
                {
                    RefreshOptionsFooter();
                }
                else
                {
                    ClearBodyMediaError(target);
                }
            }
            catch (Exception ex)
            {
                if (IsPollMediaSelectionCurrent(target, generation) && refreshOptionsFooter)
                {
                    OptionsPanel.Footer = ex.Message;
                }
                else if (IsPollMediaSelectionCurrent(target, generation))
                {
                    SetBodyMediaError(target);
                }
            }
            finally
            {
                ClearPollMediaPickerOperation(target, pickerOperation);
                if (IsPollMediaSelectionCurrent(target, generation)) _pendingPollMedia.Remove(target);
                if (!retained && temporaryFile != null)
                {
                    await DeleteTemporaryMediaFileAsync(temporaryFile);
                }
            }
        }

        private async Task PickPollVideoAsync(PollOptionViewModel target, bool refreshOptionsFooter)
        {
            var generation = BeginPollMediaSelection(target);
            if (generation == 0)
            {
                return;
            }

            StorageFile temporaryFile = null;
            Windows.Foundation.IAsyncOperation<StorageFile> pickerOperation = null;
            var retained = false;
            try
            {
                var picker = new FileOpenPicker
                {
                    ViewMode = PickerViewMode.Thumbnail,
                    SuggestedStartLocation = PickerLocationId.VideosLibrary
                };
                picker.FileTypeFilter.Add(".mp4");

                pickerOperation = picker.PickSingleFileAsync();
                TrackPollMediaPickerOperation(target, generation, pickerOperation);
                var selected = await pickerOperation;
                if (!IsPollMediaSelectionCurrent(target, generation) || selected == null)
                {
                    return;
                }

                temporaryFile = await CopyPollMediaFileAsync(selected);
                if (!IsPollMediaSelectionCurrent(target, generation))
                {
                    return;
                }

                var media = await _messageFactory.CreateVideoAsync(temporaryFile, false, false);
                if (!IsPollMediaSelectionCurrent(target, generation))
                {
                    return;
                }

                var content = media?.Delegate?.Invoke(media.InputFile, null) as InputMessageVideo;
                if (content?.Video == null)
                {
                    if (IsPollMediaSelectionCurrent(target, generation))
                    {
                        ShowUnsupportedPollMediaError(target, refreshOptionsFooter, "Additional.PollOptionUnsupportedVideo");
                    }
                    return;
                }

                target.SetMedia(new InputPollMediaVideo(content.Video), null);
                var previousFile = TrackPollMediaFile(target, temporaryFile);
                retained = true;
                if (previousFile != null)
                {
                    await DeleteTemporaryMediaFileAsync(previousFile);
                }

                if (!IsPollMediaSelectionCurrent(target, generation))
                {
                    return;
                }

                if (refreshOptionsFooter)
                {
                    RefreshOptionsFooter();
                }
                else
                {
                    ClearBodyMediaError(target);
                }
            }
            catch (Exception ex)
            {
                if (IsPollMediaSelectionCurrent(target, generation) && refreshOptionsFooter)
                {
                    OptionsPanel.Footer = ex.Message;
                }
                else if (IsPollMediaSelectionCurrent(target, generation))
                {
                    SetBodyMediaError(target);
                }
            }
            finally
            {
                ClearPollMediaPickerOperation(target, pickerOperation);
                if (IsPollMediaSelectionCurrent(target, generation)) _pendingPollMedia.Remove(target);
                if (!retained && temporaryFile != null)
                {
                    await DeleteTemporaryMediaFileAsync(temporaryFile);
                }
            }
        }

        private async Task PickPollAnimationAsync(PollOptionViewModel target)
        {
            var generation = BeginPollMediaSelection(target);
            if (generation == 0)
            {
                return;
            }

            StorageFile temporaryFile = null;
            Windows.Foundation.IAsyncOperation<StorageFile> pickerOperation = null;
            var retained = false;
            try
            {
                var picker = new FileOpenPicker
                {
                    ViewMode = PickerViewMode.Thumbnail,
                    SuggestedStartLocation = PickerLocationId.VideosLibrary
                };
                // TDLib represents poll-option animations as InputAnimation, which
                // this factory can create from an MP4 when animated is true.
                picker.FileTypeFilter.Add(".mp4");

                pickerOperation = picker.PickSingleFileAsync();
                TrackPollMediaPickerOperation(target, generation, pickerOperation);
                var selected = await pickerOperation;
                if (!IsPollMediaSelectionCurrent(target, generation) || selected == null)
                {
                    return;
                }

                temporaryFile = await CopyPollMediaFileAsync(selected);
                if (!IsPollMediaSelectionCurrent(target, generation))
                {
                    return;
                }

                var media = await _messageFactory.CreateVideoAsync(temporaryFile, true, false);
                if (!IsPollMediaSelectionCurrent(target, generation))
                {
                    return;
                }

                var content = media?.Delegate?.Invoke(media.InputFile, null) as InputMessageAnimation;
                if (content?.Animation == null)
                {
                    if (IsPollMediaSelectionCurrent(target, generation))
                    {
                        if (target == PollMedia || target == ExplanationMedia) SetBodyMediaError(target);
                        else OptionsPanel.Footer = Strings.Resources.UnsupportedMedia;
                    }
                    return;
                }

                target.SetMedia(new InputPollMediaAnimation(content.Animation), null);
                var previousFile = TrackPollMediaFile(target, temporaryFile);
                retained = true;
                if (previousFile != null)
                {
                    await DeleteTemporaryMediaFileAsync(previousFile);
                }

                if (!IsPollMediaSelectionCurrent(target, generation))
                {
                    return;
                }

                if (target == PollMedia || target == ExplanationMedia) ClearBodyMediaError(target);
                else RefreshOptionsFooter();
            }
            catch (Exception ex)
            {
                if (IsPollMediaSelectionCurrent(target, generation))
                {
                    if (target == PollMedia || target == ExplanationMedia) SetBodyMediaError(target);
                    else OptionsPanel.Footer = ex.Message;
                }
            }
            finally
            {
                ClearPollMediaPickerOperation(target, pickerOperation);
                if (IsPollMediaSelectionCurrent(target, generation)) _pendingPollMedia.Remove(target);
                if (!retained && temporaryFile != null)
                {
                    await DeleteTemporaryMediaFileAsync(temporaryFile);
                }
            }
        }

        private int BeginPollMediaSelection(PollOptionViewModel target)
        {
            if (_pollPopupClosed || target == null)
            {
                return 0;
            }

            CancelPollMediaPickerOperation(target);

            int current;
            _pollMediaGenerations.TryGetValue(target, out current);
            var next = unchecked(current + 1);
            if (next == 0)
            {
                next = 1;
            }

            _pollMediaGenerations[target] = next;
            _pendingPollMedia.Add(target);
            return next;
        }

        private bool IsPollMediaSelectionCurrent(PollOptionViewModel target, int generation)
        {
            int current;
            return !_pollPopupClosed && generation != 0 && target != null &&
                _pollMediaGenerations.TryGetValue(target, out current) && current == generation;
        }

        private void InvalidatePollMediaSelection(PollOptionViewModel target)
        {
            if (target == null)
            {
                return;
            }

            CancelPollMediaPickerOperation(target);
            _pendingPollMedia.Remove(target);

            int current;
            _pollMediaGenerations.TryGetValue(target, out current);
            var next = unchecked(current + 1);
            _pollMediaGenerations[target] = next == 0 ? 1 : next;
        }

        private void InvalidateAllPollMediaSelections()
        {
            _pollPopupClosed = true;
            foreach (var target in _pollMediaGenerations.Keys.ToList())
            {
                InvalidatePollMediaSelection(target);
            }
        }

        private void TrackPollMediaPickerOperation(PollOptionViewModel target, int generation, Windows.Foundation.IAsyncOperation<StorageFile> operation)
        {
            if (IsPollMediaSelectionCurrent(target, generation))
            {
                _pollMediaPickerOperations[target] = operation;
            }
            else
            {
                CancelPollMediaPickerOperation(operation);
            }
        }

        private void ClearPollMediaPickerOperation(PollOptionViewModel target, Windows.Foundation.IAsyncOperation<StorageFile> operation)
        {
            Windows.Foundation.IAsyncOperation<StorageFile> current;
            if (target != null && operation != null &&
                _pollMediaPickerOperations.TryGetValue(target, out current) && ReferenceEquals(current, operation))
            {
                _pollMediaPickerOperations.Remove(target);
            }
        }

        private void CancelPollMediaPickerOperation(PollOptionViewModel target)
        {
            Windows.Foundation.IAsyncOperation<StorageFile> operation;
            if (target != null && _pollMediaPickerOperations.TryGetValue(target, out operation))
            {
                _pollMediaPickerOperations.Remove(target);
                CancelPollMediaPickerOperation(operation);
            }
        }

        private static void CancelPollMediaPickerOperation(Windows.Foundation.IAsyncOperation<StorageFile> operation)
        {
            if (operation != null)
            {
                try
                {
                    operation.Cancel();
                }
                catch
                {
                    // The picker may already have completed or been canceled by the user.
                }
            }
        }

        private StorageFile TrackPollMediaFile(PollOptionViewModel target, StorageFile file)
        {
            StorageFile previous;
            _pollMediaTemporaryFiles.TryGetValue(target, out previous);
            _pollMediaTemporaryFiles[target] = file;
            return previous;
        }

        private async Task DeleteOwnedPollMediaFileAsync(PollOptionViewModel target)
        {
            StorageFile file;
            if (target != null && _pollMediaTemporaryFiles.TryGetValue(target, out file))
            {
                _pollMediaTemporaryFiles.Remove(target);
                await DeleteTemporaryMediaFileAsync(file);
            }
        }

        private static async Task DeleteTemporaryMediaFileAsync(StorageFile file)
        {
            if (file == null)
            {
                return;
            }

            try
            {
                await file.DeleteAsync();
            }
            catch
            {
                // A replaced or canceled temporary file may already have been removed.
            }
        }

        private async void ContentDialog_Closed(ContentDialog sender, ContentDialogClosedEventArgs args)
        {
            InvalidateAllPollMediaSelections();
            if (args.Result == ContentDialogResult.Primary)
            {
                // The caller builds and sends the input after the dialog closes.
                return;
            }

            var files = _pollMediaTemporaryFiles.Values.ToList();
            _pollMediaTemporaryFiles.Clear();
            foreach (var file in files)
            {
                await DeleteTemporaryMediaFileAsync(file);
            }
        }

        private void ShowUnsupportedPollMediaError(PollOptionViewModel target, bool refreshOptionsFooter, string resourceKey)
        {
            if (refreshOptionsFooter)
            {
                OptionsPanel.Footer = LocaleService.Current.GetString(resourceKey);
            }
            else
            {
                SetBodyMediaError(target);
            }
        }

        private void SetBodyMediaError(PollOptionViewModel target)
        {
            if (target == ExplanationMedia)
            {
                QuizSettings.Footer = Strings.Resources.UnsupportedMedia;
            }
            else
            {
                PollDescriptionPanel.Footer = Strings.Resources.UnsupportedMedia;
            }
        }

        private void ClearBodyMediaError(PollOptionViewModel target)
        {
            if (target == ExplanationMedia)
            {
                QuizSettings.Footer = Strings.Resources.AddAnExplanationInfo;
            }
            else
            {
                PollDescriptionPanel.Footer = string.Empty;
            }
        }

        private static async Task<StorageFile> CopyPollMediaFileAsync(StorageFile selected)
        {
            // TDLib opens InputFileLocal paths itself. Keep an app-owned copy, like
            // story and message uploads, before creating the generated upload source.
            return await selected.CopyAsync(
                ApplicationData.Current.TemporaryFolder,
                "poll-media-" + Guid.NewGuid().ToString("N") + selected.FileType,
                NameCollisionOption.GenerateUniqueName);
        }
    }

    public sealed class PollCountryOption
    {
        public PollCountryOption(string code, string displayName, bool isSelected)
        {
            Code = code;
            DisplayName = displayName;
            IsSelected = isSelected;
        }

        public string Code { get; private set; }
        public string DisplayName { get; private set; }
        public bool IsSelected { get; private set; }
    }

    internal static class PollCountrySelection
    {
        internal static int NormalizeLimit(long value, int countryCount)
        {
            if (value <= 0 || countryCount <= 0) return 0;
            return (int)Math.Min(Math.Min(value, int.MaxValue), countryCount);
        }

        internal static List<string> CreateCountryCodeList(bool isChannel, bool enabled, IEnumerable<string> selectedCodes, int maximum)
        {
            if (!isChannel || !enabled || selectedCodes == null || maximum <= 0)
            {
                return new List<string>();
            }

            return selectedCodes
                .Where(x => !string.IsNullOrWhiteSpace(x) && x.Trim().Length == 2)
                .Select(x => x.Trim().ToUpperInvariant())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .Take(maximum)
                .ToList();
        }
    }

    public class PollOptionViewModel : BindableBase
    {
        private readonly Action<PollOptionViewModel> _remove;
        private readonly bool _supportsAnimation;

        public PollOptionViewModel(bool quiz, bool focus, Action<PollOptionViewModel> remove, bool supportsAnimation = false)
        {
            _isQuiz = quiz;
            _focusOnLoaded = focus;
            _remove = remove;
            _supportsAnimation = supportsAnimation;
            RemoveCommand = new RelayCommand(() => _remove(this));
        }

        private string _text;
        public string Text
        {
            get { return _text; }
            set { Set(ref _text, value); }
        }

        private bool _isChecked;
        public bool IsChecked
        {
            get => _isChecked;
            set => Set(ref _isChecked, value);
        }

        private bool _isQuiz;
        public bool IsQuiz
        {
            get => _isQuiz;
            set => Set(ref _isQuiz, value);
        }

        private bool _focusOnLoaded;
        public bool FocusOnLoaded
        {
            get { return _focusOnLoaded; }
            set { Set(ref _focusOnLoaded, value); }
        }

        public RelayCommand RemoveCommand { get; }

        private InputPollMedia _media;
        public InputPollMedia Media
        {
            get => _media;
            private set => Set(ref _media, value);
        }

        private ImageSource _mediaPreview;
        public ImageSource MediaPreview
        {
            get => _mediaPreview;
            private set => Set(ref _mediaPreview, value);
        }

        public Visibility MediaIconVisibility => MediaPreview == null ? Visibility.Visible : Visibility.Collapsed;
        public Visibility MediaPreviewVisibility => MediaPreview != null ? Visibility.Visible : Visibility.Collapsed;
        public string MediaButtonName => Media is InputPollMediaLink
            ? Strings.Resources.PollOptionEditLink
            : Media != null
                ? Strings.Resources.PollOptionEditMedia
                : Strings.Resources.PollOptionAddMedia;

        public Symbol MediaIcon
        {
            get
            {
                if (Media is InputPollMediaLink)
                {
                    return Symbol.Link;
                }
                if (Media is InputPollMediaVideo)
                {
                    return Symbol.Video;
                }
                if (Media is InputPollMediaAnimation)
                {
                    return Symbol.Play;
                }

                return Symbol.Pictures;
            }
        }

        public void SetMedia(InputPollMedia media, ImageSource preview)
        {
            Media = media;
            MediaPreview = preview;
            RaisePropertyChanged(() => MediaIcon);
            RaisePropertyChanged(() => MediaIconVisibility);
            RaisePropertyChanged(() => MediaPreviewVisibility);
        }
    }
}
