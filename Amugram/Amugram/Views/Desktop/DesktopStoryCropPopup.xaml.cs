// Copyright (c) Fela Ameghino 2015-2026. GPL-3.0.
// Unigram 2738a528 crop workspace; retained Mobile Win2D export adapter.
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Microsoft.Graphics.Canvas;
using Amugram.Controls;
using Amugram.Services;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Desktop
{
    public sealed partial class DesktopStoryCropPopup : OverlayPage
    {
        private readonly StorageFile _source;
        private readonly DesktopImageCropperState _initial;
        private readonly Stack<DesktopImageCropperState> _undo = new Stack<DesktopImageCropperState>(), _redo = new Stack<DesktopImageCropperState>();
        private DesktopImageCropperState _current;
        private SoftwareBitmap _decoded;
        private bool _loaded, _restoring, _busy, _closed;
        public StorageFile EditedFile { get; private set; }
        public DesktopImageCropperState ResultState { get; private set; }
        public Matrix3x2 PreviewDelta { get; private set; } = Matrix3x2.Identity;
        private Matrix3x2 _previousPreview;
        public DesktopStoryCropPopup(StorageFile source, DesktopImageCropperState initial)
        {
            InitializeComponent(); _source = source; _initial = initial;
            Cropper.IsFrame = true; Cropper.IsCropEnabled = true;
            Toolbar.CanChangeProportions = false; Toolbar.Attach(Cropper);
            Cropper.Changed += Changed;
            Cropper.SourceDecoded += (s, bitmap) => { _decoded?.Dispose(); _decoded = bitmap; };
            Loaded += OnLoaded;
            Unloaded += (s, e) => { _closed = true; Toolbar.Detach(); Cropper.Changed -= Changed; _decoded?.Dispose(); _decoded = null; };
        }
        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (_loaded) return;
            try
            {
                await Cropper.SetSourceAsync(_source, proportions: BitmapProportions.NineOverSixteen);
                if (_closed) { _decoded?.Dispose(); _decoded = null; return; }
                if (_decoded == null) { await MessagePopup.ShowAsync(LocaleService.Current.GetString("Desktop.ErrorOccurred"), LocaleService.Current.GetString("Desktop.StoryCrop"), Strings.Resources.OK); return; }
                if (_initial != null) Cropper.SetState(_initial);
                _previousPreview = _initial == null
                    ? FitPreviewMatrix(_decoded.PixelWidth, _decoded.PixelHeight)
                    : ExportMatrix(Cropper.CropRectangle, Cropper.Orientation, Cropper.Flip, Cropper.Angle, _decoded.PixelWidth, _decoded.PixelHeight) * Matrix3x2.CreateScale(0.4f);
                _current = Cropper.GetState(); _loaded = true; Next.IsEnabled = true;
            }
            catch (Exception ex) { if (!_closed) await MessagePopup.ShowAsync(ex.Message, LocaleService.Current.GetString("Desktop.StoryCrop"), Strings.Resources.OK); }
        }
        private void Changed(object sender, EventArgs e)
        {
            if (!_loaded || _restoring || _busy) return;
            var state = Cropper.GetState();
            if (state.Matches(_current)) return;
            _undo.Push(_current); _redo.Clear(); _current = state; UpdateHistory();
        }
        private void UpdateHistory() { Undo.IsEnabled = !_busy && _undo.Count > 0; Redo.IsEnabled = !_busy && _redo.Count > 0; }
        private void Undo_Click(object sender, RoutedEventArgs e) => Restore(_undo, _redo);
        private void Redo_Click(object sender, RoutedEventArgs e) => Restore(_redo, _undo);
        private void Restore(Stack<DesktopImageCropperState> from, Stack<DesktopImageCropperState> to)
        {
            if (_busy || from.Count == 0) return;
            _restoring = true;
            try { to.Push(_current); _current = from.Pop(); Cropper.SetState(_current); }
            finally { _restoring = false; UpdateHistory(); }
        }
        private void Cancel_Click(object sender, RoutedEventArgs e) => Hide(ContentDialogResult.None);
        private async void Next_Click(object sender, RoutedEventArgs e)
        {
            if (_busy || !_loaded) return;
            _busy = true; Next.IsEnabled = false; Toolbar.IsHitTestVisible = false; Cropper.IsHitTestVisible = false; UpdateHistory();
            var state = Cropper.GetState(); var rectangle = Cropper.CropRectangle;
            var rotation = Cropper.Orientation; var flip = Cropper.Flip; var angle = Cropper.Angle;
            var nextPreview = ExportMatrix(rectangle, rotation, flip, angle, _decoded.PixelWidth, _decoded.PixelHeight) * Matrix3x2.CreateScale(0.4f);
            try
            {
                var output = await ExportAsync(_source, rectangle, rotation, flip, angle);
                if (_closed) return;
                PreviewDelta = PreviewChangeMatrix(_previousPreview, nextPreview);
                EditedFile = output; ResultState = state; Hide(ContentDialogResult.Primary);
            }
            catch (Exception ex) { if (!_closed) await MessagePopup.ShowAsync(ex.Message, LocaleService.Current.GetString("Desktop.StoryCrop"), Strings.Resources.OK); }
            finally { _busy = false; if (!_closed) { Next.IsEnabled = true; Toolbar.IsHitTestVisible = true; Cropper.IsHitTestVisible = true; UpdateHistory(); } }
        }
        internal static Matrix3x2 ExportMatrix(Rect rectangle, DesktopImageRotation rotation, DesktopImageFlip flip, double angle, float width, float height)
        {
            var quarter = rotation == DesktopImageRotation.Clockwise90Degrees || rotation == DesktopImageRotation.Clockwise270Degrees;
            var orientedWidth = quarter ? height : width; var orientedHeight = quarter ? width : height;
            var cropWidth = rectangle.Width * orientedWidth;
            var center = new Vector2((float)((rectangle.X + rectangle.Width / 2) * orientedWidth), (float)((rectangle.Y + rectangle.Height / 2) * orientedHeight));
            return DesktopImageOrientation.GetMatrix(rotation, flip, width, height)
                * Matrix3x2.CreateTranslation(-center)
                * Matrix3x2.CreateRotation((float)(angle * Math.PI / 180))
                * Matrix3x2.CreateScale((float)(720 / cropWidth))
                * Matrix3x2.CreateTranslation(360, 640);
        }
        internal static Matrix3x2 FitPreviewMatrix(float width, float height)
        {
            var scale = Math.Min(288 / width, 512 / height);
            return Matrix3x2.CreateScale(scale) * Matrix3x2.CreateTranslation((288 - width * scale) / 2, (512 - height * scale) / 2);
        }
        internal static Matrix3x2 PreviewChangeMatrix(Matrix3x2 previous, Matrix3x2 next)
        {
            if (!Matrix3x2.Invert(previous, out var inverse)) throw new InvalidOperationException("Invalid previous crop transform.");
            return inverse * next;
        }
        private static async Task<StorageFile> ExportAsync(StorageFile file, Rect rectangle, DesktopImageRotation rotation, DesktopImageFlip flip, double angle)
        {
            if (rectangle.Width <= 0 || rectangle.Height <= 0) throw new InvalidOperationException("Invalid crop rectangle.");
            using (var stream = await file.OpenReadAsync())
            {
                var decoder = await BitmapDecoder.CreateAsync(stream);
                // Cap the phone's working bitmap; do not decode a full-resolution
                // camera image twice alongside the editor and the chat cache.
                var scale = Math.Min(1, 1536d / Math.Max(decoder.PixelWidth, decoder.PixelHeight));
                var transform = new BitmapTransform { ScaledWidth = (uint)Math.Max(1, Math.Round(decoder.PixelWidth * scale)), ScaledHeight = (uint)Math.Max(1, Math.Round(decoder.PixelHeight * scale)), InterpolationMode = BitmapInterpolationMode.Fant };
                using (var pixels = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, transform, ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage))
                using (var bitmap = CanvasBitmap.CreateFromSoftwareBitmap(CanvasDevice.GetSharedDevice(), pixels))
                using (var target = new CanvasRenderTarget(CanvasDevice.GetSharedDevice(), 720, 1280, 96))
                {
                    using (var draw = target.CreateDrawingSession()) { draw.Clear(Windows.UI.Colors.Black); draw.Transform = ExportMatrix(rectangle, rotation, flip, angle, pixels.PixelWidth, pixels.PixelHeight); draw.DrawImage(bitmap); }
                    var result = await ApplicationData.Current.TemporaryFolder.CreateFileAsync("story-crop-" + Guid.NewGuid().ToString("N") + ".png");
                    using (var output = await result.OpenAsync(FileAccessMode.ReadWrite)) await target.SaveAsync(output, CanvasBitmapFileFormat.Png);
                    return result;
                }
            }
        }
    }
}
