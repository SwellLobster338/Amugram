using System;
using Amugram.Collections;
using Amugram.Entities;
using Amugram.ViewModels;
using Windows.Media.Capture;
using Windows.Storage;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Controls
{
    public sealed partial class AttachPickerFlyout : UserControl
    {
        public DialogViewModel ViewModel => DataContext as DialogViewModel;

        public AttachPickerFlyout()
        {
            InitializeComponent();
            SelectedItems = new System.Collections.Generic.List<StorageMedia>();
            Library.ItemsSource = MediaLibraryCollection.GetForCurrentView();
        }

        private System.Collections.Generic.IList<StorageMedia> SelectedItems
        {
            get;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            SelectedItems.Clear();
            ItemSelectionChanged?.Invoke(this, new MediaSelectedItemsEventArgs(SelectedItems));
            // MenuFlyout normally sizes itself to the intrinsic width of its
            // contents. On the phone this leaves a narrow centered column even
            // though the gallery is the primary attachment surface. Give the
            // embedded picker the full logical viewport width; the flyout host
            // still clips it to the usable window bounds.
            var availableWidth = Math.Max(0, Window.Current.Bounds.Width);
            Width = availableWidth;
            ContentPanel.Width = availableWidth;
            Library.Width = availableWidth;
            Library.MinWidth = availableWidth;
        }

        private void CheckBox_Unchecked(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.DataContext is StorageMedia sm)
                SelectedItems.Remove(sm);
            ItemSelectionChanged?.Invoke(this, new MediaSelectedItemsEventArgs(SelectedItems));
        }

        private void CheckBox_Checked(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.DataContext is StorageMedia sm)
            {
                // A virtualized ListView can load a checkbox more than once for the
                // same media item. Keep selection idempotent when restoring its state.
                if (!SelectedItems.Contains(sm))
                    SelectedItems.Add(sm);
            }
            ItemSelectionChanged?.Invoke(this, new MediaSelectedItemsEventArgs(SelectedItems));
        }

        private void CheckBox_Loaded(object sender, RoutedEventArgs e)
        {
            if (sender is CheckBox cb)
            {
                var selected = cb.DataContext is StorageMedia media && SelectedItems.Contains(media);
                if (cb.IsChecked != selected)
                    cb.IsChecked = selected;
            }
        }

        private void Library_ItemClick(object sender, ItemClickEventArgs e)
        {
            ItemClick?.Invoke(this, new MediaSelectedEventArgs((StorageMedia)e.ClickedItem, true));
        }

        private async void Camera_Click(object sender, RoutedEventArgs e)
        {
            var capture = new CameraCaptureUI();
            //capture.PhotoSettings.AllowCropping = true;
            capture.PhotoSettings.Format = CameraCaptureUIPhotoFormat.Jpeg;
            capture.PhotoSettings.MaxResolution = CameraCaptureUIMaxPhotoResolution.HighestAvailable;
            capture.VideoSettings.Format = CameraCaptureUIVideoFormat.Mp4;
            capture.VideoSettings.MaxResolution = CameraCaptureUIMaxVideoResolution.HighestAvailable;

            var file = await capture.CaptureFileAsync(CameraCaptureUIMode.PhotoOrVideo);
            if (file != null)
            {
                if (file.ContentType.Equals("video/mp4"))
                {
                    if (Services.SettingsService.Current.SaveCameraMediaInGallery) await file.CopyAsync(KnownFolders.CameraRoll, DateTime.Now.ToString("UM_yyyyMMdd_HH_mm_ss") + ".mp4", NameCollisionOption.GenerateUniqueName);
                    ItemClick?.Invoke(this, new MediaSelectedEventArgs(await StorageVideo.CreateAsync(file), false));
                }
                else
                {
                    if (Services.SettingsService.Current.SaveCameraMediaInGallery) await file.CopyAsync(KnownFolders.CameraRoll, DateTime.Now.ToString("UM_yyyyMMdd_HH_mm_ss") + ".jpg", NameCollisionOption.GenerateUniqueName);
                    ItemClick?.Invoke(this, new MediaSelectedEventArgs(await StoragePhoto.CreateAsync(file), false));
                }
            }
        }

        public event EventHandler<MediaSelectedEventArgs> ItemClick;
        public event EventHandler<MediaSelectedItemsEventArgs> ItemSelectionChanged;
    }

    public class MediaSelectedEventArgs
    {
        public StorageMedia Item { get; private set; }

        public bool IsLocal { get; private set; }

        public MediaSelectedEventArgs(StorageMedia item, bool local)
        {
            Item = item;
            IsLocal = local;
        }
    }

    public class MediaSelectedItemsEventArgs
    {
        public System.Collections.Generic.IList<StorageMedia> SelectedItems { get; private set; }

        public MediaSelectedItemsEventArgs(System.Collections.Generic.IList<StorageMedia> selectedItems)
        {
            SelectedItems = selectedItems;
        }
    }
}
