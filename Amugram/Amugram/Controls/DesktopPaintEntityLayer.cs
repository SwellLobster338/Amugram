// Copyright (c) Fela Ameghino 2015-2026. GPL-3.0.
// PaintEntityLayer text layout/selection, Unigram 2738a528. Mobile Win2D host.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using System.Runtime.InteropServices.WindowsRuntime;
using Amugram.Controls.DesktopMedia;
using Amugram.Services;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.Text;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.Graphics.Effects;
using Microsoft.Graphics.Canvas.Effects;

namespace Amugram.Controls
{
    public sealed class DesktopPaintEntityLayer : Grid
    {
        private readonly List<PaintEntity> _entities = new List<PaintEntity>();
        private readonly Dictionary<PaintEntity, PaintTextVisual> _visuals = new Dictionary<PaintEntity, PaintTextVisual>();
        private readonly Dictionary<PaintEntity, Matrix3x2> _transforms = new Dictionary<PaintEntity, Matrix3x2>();
        private readonly Dictionary<PaintEntity, CanvasBitmap> _rasters = new Dictionary<PaintEntity, CanvasBitmap>();
        private readonly Dictionary<PaintEntity, string> _formats = new Dictionary<PaintEntity, string>();
        private bool _visible;
        private int _generation;
        private readonly TextBox _editor;
        private CanvasControl _canvas;
        private PaintEntity _editing;
        private bool _updatingEditor;
        private Vector2 _last;
        private uint? _pointer;
        private uint? _pinchPointer;
        private Vector2 _second, _gestureVector, _gestureCenter;
        private Matrix3x2 _gestureExtra;
        private int _handle;
        private CanvasStrokeStyle _dashStyle;
        public PaintEntity Selected { get; private set; }
        public IReadOnlyList<PaintEntity> Entities => _entities;
        public event EventHandler SelectionChanged;
        public event EventHandler Changed;
        public event Action<PaintEntity> EntityCreated;
        public event Action<PaintEntity> EntityDeleted;
        public Vector2 ImageSize => new Vector2((float)Math.Max(1, ActualWidth > 0 ? ActualWidth : double.IsNaN(Width) ? 1 : Width),
            (float)Math.Max(1, ActualHeight > 0 ? ActualHeight : double.IsNaN(Height) ? 1 : Height));

        public DesktopPaintEntityLayer()
        {
            Background = new SolidColorBrush(Colors.Transparent); IsHitTestVisible = false;
            var resources = new ResourceDictionary { Source = new Uri("ms-appx:///Controls/DesktopPaintResources.xaml") };
            _editor = new TextBox
            {
                Style = (Style)resources["DesktopPaintTextBoxStyle"], AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
                IsSpellCheckEnabled = false, Visibility = Visibility.Collapsed, HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top, RenderTransform = new MatrixTransform(),
                PlaceholderText = LocaleService.Current.GetString("Desktop.TextPlaceholder")
            };
            Children.Add(_editor); _editor.TextChanged += Editor_TextChanged;
            Loaded += OnLoaded; Unloaded += OnUnloaded;
            SizeChanged += (s, e) => { UpdateEditor(); Invalidate(); };
            PointerPressed += OnPointerPressed; PointerMoved += OnPointerMoved;
            PointerReleased += OnPointerReleased; PointerCanceled += OnPointerReleased; PointerCaptureLost += OnPointerReleased;
            DoubleTapped += (s, e) => { if (Selected?.Type == PaintEntityType.Text) { BeginEdit(Selected); e.Handled = true; } };
            RightTapped += OnRightTapped;
        }
        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            _visible = true;
            if (_canvas != null) return;
            _canvas = new CanvasControl { IsHitTestVisible = false };
            _canvas.Draw += OnDraw;
            _canvas.CreateResources += (s, args) =>
            {
                ClearVisuals(); DisposeRasters(); args.TrackAsyncAction(ReloadRastersAsync().AsAsyncAction());
            };
            Children.Insert(0, _canvas); Invalidate();
        }
        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            _visible = false; _generation++;
            EndEdit(); _pointer = _pinchPointer = null; ReleasePointerCaptures(); ClearVisuals(); DisposeRasters();
            _dashStyle?.Dispose(); _dashStyle = null;
            if (_canvas != null) { _canvas.Draw -= OnDraw; Children.Remove(_canvas); _canvas.RemoveFromVisualTree(); _canvas = null; }
        }
        private void ClearVisuals() { foreach (var visual in _visuals.Values) visual.Dispose(); _visuals.Clear(); }
        private void DisposeRasters() { foreach (var raster in _rasters.Values) raster.Dispose(); _rasters.Clear(); }
        private async Task ReloadRastersAsync()
        {
            int generation = _generation;
            foreach (var entity in _entities.Where(PaintEntityRenderer.IsSticker).ToArray())
            {
                if (_rasters.ContainsKey(entity)) continue;
                try
                {
                    var bitmap = await DesktopStickerRaster.DecodeAsync(entity.StickerFile.Local.Path, _formats.TryGetValue(entity, out var format) ? format : null, entity.StickerWidth, entity.StickerHeight);
                    if (!_visible || generation != _generation || !_entities.Contains(entity)) { bitmap.Dispose(); continue; }
                    if (_rasters.TryGetValue(entity, out var old)) old.Dispose();
                    _rasters[entity] = bitmap;
                }
                catch (Exception ex) { Amugram.Common.MediaTrace.Write("editor.sticker.reload", ex.GetType().Name); }
            }
            Invalidate();
        }
        public async Task PrepareExportAsync()
        {
            EndEdit(); await ReloadRastersAsync();
            if (_entities.Any(entity => PaintEntityRenderer.IsSticker(entity) && !_rasters.ContainsKey(entity)))
                throw new InvalidOperationException(LocaleService.Current.GetString("Desktop.ErrorOccurred"));
        }
        public void Clear()
        {
            EndEdit(); _generation++; _entities.Clear(); _transforms.Clear(); _formats.Clear(); Selected = null; ClearVisuals();
            DisposeRasters(); Invalidate();
            SelectionChanged?.Invoke(this, EventArgs.Empty); Changed?.Invoke(this, EventArgs.Empty);
        }
        public void Select(PaintEntity entity)
        {
            if (Selected == entity) return;
            EndEdit(); Selected = entity; Invalidate(); SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
        public PaintEntity AddText(string text = "", bool edit = true)
        {
            EndEdit();
            var entity = new PaintEntity { Type = PaintEntityType.Text, Position = new Vector2(.5f), Color = Colors.White, Frame = PaintTextFrame.Filled, Alignment = PaintTextAlignment.Center, Font = PaintTextFont.Regular, TextSize = 1, Text = text };
            _entities.Add(entity); EntityCreated?.Invoke(entity); Select(entity); if (edit) BeginEdit(entity); Changed?.Invoke(this, EventArgs.Empty); return entity;
        }
        public PaintEntity AddShape(PaintShapeKind kind, bool filled, Color color, float weight)
        {
            EndEdit();
            var height = PaintEntityRenderer.Reference * ImageSize.Y / ImageSize.X;
            var radius = Math.Min(PaintEntityRenderer.Reference, height) / 5;
            var entity = new PaintEntity { Type = PaintEntityType.Shape, Shape = kind, ShapeFilled = filled, ShapeWeight = weight,
                Color = color, ShapeSize = new Vector2(radius), Position = new Vector2(.5f), Scale = 1 };
            entity.ShapeTail = new Vector2(radius * .8f, radius * 1.2f + PaintEntityRenderer.GetShapeThickness(entity));
            entity.ArrowTip = new Vector2(0, -height / 6); entity.ArrowBend = new Vector2(1, 0);
            entity.ArrowStart = new Vector2(0, height / 6); entity.ArrowHead = height / 6;
            _entities.Add(entity); EntityCreated?.Invoke(entity); Select(entity); NotifyChanged(); return entity;
        }
        public void AddRecognizedShape(RecognizedShape shape, Color color, float weight)
        {
            var entity = shape.ToEntity(ImageSize.X / PaintEntityRenderer.Reference, color, weight);
            entity.Position = shape.Center / ImageSize;
            _entities.Add(entity); EntityCreated?.Invoke(entity); NotifyChanged();
        }
        public async Task AddStickerAsync(IProtoService service, Telegram.Td.Api.File file, int width, int height, bool tinted, bool animation, string format)
        {
            var generation = _generation;
            if (file.Local?.IsDownloadingCompleted != true)
                file = await service.SendAsync(new Telegram.Td.Api.DownloadFile(file.Id, 16, 0, 0, true)) as Telegram.Td.Api.File;
            if (generation != _generation || !_visible) return;
            if (file?.Local?.IsDownloadingCompleted != true) throw new InvalidOperationException(LocaleService.Current.GetString("Desktop.ErrorOccurred"));
            var bitmap = await DesktopStickerRaster.DecodeAsync(file.Local.Path, format, width, height);
            if (generation != _generation || !_visible) { bitmap.Dispose(); return; }
            EndEdit();
            var entity = new PaintEntity { Type = animation ? PaintEntityType.Animation : PaintEntityType.Sticker,
                StickerFile = file, StickerRemoteId = file.Remote?.Id, StickerWidth = width, StickerHeight = height,
                StickerTinted = tinted, Position = new Vector2(.5f), Scale = Math.Min(1, ImageSize.Y / ImageSize.X) * 1.5f };
            _entities.Add(entity); _formats[entity] = format; _rasters[entity] = bitmap; EntityCreated?.Invoke(entity); Select(entity); NotifyChanged();
        }
        public void BeginEdit(PaintEntity entity)
        {
            if (entity == null || entity.Type != PaintEntityType.Text || !_entities.Contains(entity)) return;
            Select(entity); _editing = entity;
            _updatingEditor = true; _editor.Text = entity.Text ?? ""; _updatingEditor = false;
            _editor.Visibility = Visibility.Visible; UpdateEditor(); _editor.Focus(FocusState.Programmatic); _editor.Select(_editor.Text.Length, 0); Invalidate();
        }
        public void EndEdit()
        {
            if (_editing == null) return;
            var entity = _editing; _editing = null; _editor.Visibility = Visibility.Collapsed;
            Windows.UI.ViewManagement.InputPane.GetForCurrentView().TryHide();
            if (string.IsNullOrWhiteSpace(entity.Text)) Remove(entity);
            Invalidate();
        }
        public void Remove(PaintEntity entity, bool deleted = true)
        {
            if (entity == null) return;
            if (_editing == entity) { _editing = null; _editor.Visibility = Visibility.Collapsed; }
            _entities.Remove(entity); if (deleted) { _transforms.Remove(entity); _formats.Remove(entity); }
            if (_rasters.TryGetValue(entity, out var raster)) { raster.Dispose(); _rasters.Remove(entity); }
            if (_visuals.TryGetValue(entity, out var visual)) { visual.Dispose(); _visuals.Remove(entity); }
            if (Selected == entity) { Selected = null; SelectionChanged?.Invoke(this, EventArgs.Empty); }
            Invalidate(); Changed?.Invoke(this, EventArgs.Empty);
            if (deleted) EntityDeleted?.Invoke(entity);
        }
        public async Task RestoreAsync(PaintEntity entity)
        {
            if (_entities.Contains(entity)) return;
            var generation = _generation;
            if (PaintEntityRenderer.IsSticker(entity))
            {
                var bitmap = await DesktopStickerRaster.DecodeAsync(entity.StickerFile.Local.Path, _formats.TryGetValue(entity, out var format) ? format : null, entity.StickerWidth, entity.StickerHeight);
                if (!_visible || generation != _generation) { bitmap.Dispose(); return; }
                _rasters[entity] = bitmap;
            }
            if (!_visible || generation != _generation) return;
            _entities.Add(entity); Select(entity); NotifyChanged();
        }
        public void NotifyChanged() { UpdateEditor(); Invalidate(); Changed?.Invoke(this, EventArgs.Empty); }
        public void Deselect() { EndEdit(); Select(null); }
        public void ApplyPreviewTransform(Matrix3x2 transform)
        {
            EndEdit();
            foreach (var entity in _entities) _transforms[entity] = Extra(entity) * transform;
            UpdateEditor(); Invalidate();
        }
        private Matrix3x2 Extra(PaintEntity entity) => _transforms.TryGetValue(entity, out var matrix) ? matrix : Matrix3x2.Identity;
        private Matrix3x2 GetTransform(PaintEntity entity, Rect bounds) => PaintEntityRenderer.GetTransform(entity, bounds, ImageSize, entity.Type == PaintEntityType.Text && Extra(entity).GetDeterminant() < 0) * Extra(entity);
        private string Placeholder(PaintEntity entity) => entity == _editing ? _editor.PlaceholderText : null;
        private PaintTextVisual GetVisual(PaintEntity entity)
        {
            if (_visuals.TryGetValue(entity, out var visual))
            {
                if (visual.Matches(entity, Placeholder(entity))) return visual;
                visual.Dispose(); _visuals.Remove(entity);
            }
            visual = PaintEntityRenderer.CreateText(CanvasDevice.GetSharedDevice(), entity, Placeholder(entity));
            _visuals[entity] = visual; return visual;
        }
        private Rect Bounds(PaintEntity entity) => entity.Type == PaintEntityType.Shape ? PaintEntityRenderer.GetShapeBounds(entity)
            : PaintEntityRenderer.IsSticker(entity) ? PaintEntityRenderer.GetStickerBounds(entity) : GetVisual(entity).Bounds;
        private void OnDraw(CanvasControl sender, CanvasDrawEventArgs args)
        {
            Draw(args.DrawingSession, true);
            if (Selected != null) DrawSelection(args.DrawingSession, Selected, Bounds(Selected));
        }
        public void Draw(CanvasDrawingSession session, bool editing = false)
        {
            var previous = session.Transform;
            foreach (var entity in _entities)
            {
                var bounds = Bounds(entity);
                session.Transform = GetTransform(entity, bounds) * previous;
                if (entity.Type == PaintEntityType.Shape) PaintEntityRenderer.DrawShape(session, entity);
                else if (entity.Type == PaintEntityType.Text) PaintEntityRenderer.DrawContent(session, entity, GetVisual(entity), !editing || entity != _editing);
                else if (_rasters.TryGetValue(entity, out var raster))
                {
                    if (entity.StickerTinted)
                    {
                        using (var white = new ColorMatrixEffect { Source = raster, ColorMatrix = new Matrix5x4 { M44 = 1, M51 = 1, M52 = 1, M53 = 1 } })
                            session.DrawImage(white, bounds, new Rect(0, 0, raster.Size.Width, raster.Size.Height));
                    }
                    else session.DrawImage(raster, bounds);
                }
            }
            session.Transform = previous;
        }
        private void Invalidate() => _canvas?.Invalidate();
        private void UpdateEditor()
        {
            var entity = _editing;
            if (entity == null || ActualWidth <= 0) return;
            var visual = GetVisual(entity); var k = ImageSize.X / PaintEntityRenderer.Reference;
            PaintEntityRenderer.GetColors(entity, out var foreground, out _);
            PaintEntityRenderer.GetFont(entity.Font, out string family, out FontWeight weight, out FontStyle style, out FontStretch stretch);
            if (_editor.FontFamily?.Source != family) _editor.FontFamily = new FontFamily(family);
            _editor.FontWeight = weight; _editor.FontStyle = style; _editor.FontStretch = stretch;
            _editor.FontSize = PaintEntityRenderer.GetFontSize(entity) * k; _editor.MaxWidth = PaintEntityRenderer.MaxWidth * k;
            _editor.TextAlignment = entity.Alignment == PaintTextAlignment.Center ? TextAlignment.Center : entity.Alignment == PaintTextAlignment.Right ? TextAlignment.Right : TextAlignment.Left;
            _editor.Foreground = new SolidColorBrush(foreground); _editor.SelectionHighlightColor = new SolidColorBrush(Color.FromArgb(0x66, foreground.R, foreground.G, foreground.B));
            var origin = new Vector2((float)visual.Layout.LayoutBounds.X, 0);
            var matrix = Matrix3x2.CreateScale(1 / k) * Matrix3x2.CreateTranslation(origin) * GetTransform(entity, visual.Bounds);
            ((MatrixTransform)_editor.RenderTransform).Matrix = ToMatrix(matrix);
        }
        private static Matrix ToMatrix(Matrix3x2 value) => new Matrix(value.M11, value.M12, value.M21, value.M22, value.M31, value.M32);
        private void Editor_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_updatingEditor || _editing == null) return;
            _editing.Text = _editor.Text; NotifyChanged();
        }
        private float GetUnit(PaintEntity entity)
        {
            var matrix = GetTransform(entity, Bounds(entity));
            return 1 / Math.Max(.001f, new Vector2(matrix.M11, matrix.M12).Length());
        }
        private Rect GetFrame(PaintEntity entity, Rect bounds)
        {
            var unit = GetUnit(entity);
            return new Rect(bounds.X - 12 * unit, bounds.Y - 12 * unit, bounds.Width + 24 * unit, bounds.Height + 24 * unit);
        }
        private void DrawSelection(CanvasDrawingSession session, PaintEntity entity, Rect bounds)
        {
            var unit = GetUnit(entity); var frame = GetFrame(entity, bounds);
            if (_dashStyle == null) _dashStyle = new CanvasStrokeStyle { CustomDashStyle = new float[] { 5, 5 }, DashCap = CanvasCapStyle.Round, StartCap = CanvasCapStyle.Round, EndCap = CanvasCapStyle.Round };
            var previous = session.Transform; session.Transform = GetTransform(entity, bounds) * previous;
            var shadow = new Rect(frame.X + .75 * unit, frame.Y + .75 * unit, frame.Width, frame.Height);
            session.DrawRoundedRectangle(shadow, 12 * unit, 12 * unit, Color.FromArgb(0x50, 0, 0, 0), 2 * unit, _dashStyle);
            session.DrawRoundedRectangle(frame, 12 * unit, 12 * unit, Colors.White, 2 * unit, _dashStyle);
            var y = (float)(frame.Y + frame.Height / 2);
            foreach (float x in new[] { (float)frame.Left, (float)frame.Right })
            {
                session.FillCircle(x, y, 5.66f * unit, Color.FromArgb(255, 82, 157, 215));
                session.DrawCircle(x, y, 5.66f * unit, Colors.White, 2.66f * unit);
            }
            session.Transform = previous;
        }
        private PaintEntity Hit(Vector2 point)
        {
            for (int i = _entities.Count - 1; i >= 0; i--)
            {
                var entity = _entities[i]; var bounds = Bounds(entity);
                if (Matrix3x2.Invert(GetTransform(entity, bounds), out var inverse))
                {
                    var local = Vector2.Transform(point, inverse);
                    if (GetFrame(entity, bounds).Contains(new Point(local.X, local.Y))) return entity;
                }
            }
            return null;
        }
        private void OnPointerPressed(object sender, PointerRoutedEventArgs e)
        {
            var point = e.GetCurrentPoint(this); var local = new Vector2((float)point.Position.X, (float)point.Position.Y);
            if (_pointer.HasValue)
            {
                if (!_pinchPointer.HasValue && Selected != null && e.Pointer.PointerDeviceType == Windows.Devices.Input.PointerDeviceType.Touch && CapturePointer(e.Pointer))
                {
                    _pinchPointer = e.Pointer.PointerId; _second = local; _gestureCenter = (_last + local) / 2;
                    _gestureVector = local - _last; _gestureExtra = Extra(Selected); _handle = 0; e.Handled = true;
                }
                return;
            }
            if (e.Pointer.PointerDeviceType == Windows.Devices.Input.PointerDeviceType.Mouse && !point.Properties.IsLeftButtonPressed) return;
            _handle = 0;
            if (Selected != null)
            {
                var bounds = Bounds(Selected); var frame = GetFrame(Selected, bounds); var matrix = GetTransform(Selected, bounds);
                var left = Vector2.Transform(new Vector2((float)frame.Left, (float)(frame.Y + frame.Height / 2)), matrix);
                var right = Vector2.Transform(new Vector2((float)frame.Right, (float)(frame.Y + frame.Height / 2)), matrix);
                if (Vector2.Distance(local, left) <= 19.5f || Vector2.Distance(local, right) <= 19.5f)
                {
                    _handle = 1; _gestureCenter = (left + right) / 2; _gestureVector = local - _gestureCenter; _gestureExtra = Extra(Selected);
                }
            }
            if (_handle != 0 && CapturePointer(e.Pointer)) { EndEdit(); _pointer = e.Pointer.PointerId; _last = local; e.Handled = true; return; }
            var hit = Hit(local); EndEdit(); if (hit != null && !_entities.Contains(hit)) hit = null; Select(hit);
            if (hit != null && CapturePointer(e.Pointer)) { _pointer = e.Pointer.PointerId; _last = local; e.Handled = true; }
        }
        private void OnPointerMoved(object sender, PointerRoutedEventArgs e)
        {
            if ((_pointer != e.Pointer.PointerId && _pinchPointer != e.Pointer.PointerId) || Selected == null) return;
            var point = e.GetCurrentPoint(this); var local = new Vector2((float)point.Position.X, (float)point.Position.Y);
            if (_pinchPointer.HasValue)
            {
                if (_pointer == e.Pointer.PointerId) _last = local; else _second = local;
                _transforms[Selected] = _gestureExtra * GestureTransform(_gestureVector, _second - _last, _gestureCenter, (_last + _second) / 2,
                    Selected.Scale * (float)Math.Sqrt(Math.Abs(_gestureExtra.GetDeterminant())));
                NotifyChanged(); e.Handled = true; return;
            }
            if (_handle != 0)
            {
                _transforms[Selected] = _gestureExtra * GestureTransform(_gestureVector, local - _gestureCenter, _gestureCenter, _gestureCenter,
                    Selected.Scale * (float)Math.Sqrt(Math.Abs(_gestureExtra.GetDeterminant())));
                NotifyChanged(); e.Handled = true; return;
            }
            var delta = local - _last; _last = local;
            _transforms[Selected] = Extra(Selected) * Matrix3x2.CreateTranslation(delta); NotifyChanged(); e.Handled = true;
        }
        private void OnPointerReleased(object sender, PointerRoutedEventArgs e)
        {
            if (_pinchPointer == e.Pointer.PointerId) _pinchPointer = null;
            else if (_pointer == e.Pointer.PointerId)
            {
                _pointer = _pinchPointer; _last = _second; _pinchPointer = null;
            }
            else return;
            _handle = 0; ReleasePointerCapture(e.Pointer); e.Handled = true;
        }
        internal static Matrix3x2 GestureTransform(Vector2 from, Vector2 to, Vector2 center, Vector2 nextCenter, float currentScale)
        {
            var scale = Math.Max(.001f, currentScale);
            var factor = DesktopImageOrientation.Clamp(to.Length() / Math.Max(.001f, from.Length()), .1f / scale, 30f / scale);
            var angle = Math.Atan2(to.Y, to.X) - Math.Atan2(from.Y, from.X);
            var snap = Math.Round(angle / (Math.PI / 2)) * Math.PI / 2;
            if (Math.Abs(angle - snap) < 4 * Math.PI / 180) angle = snap;
            return Matrix3x2.CreateTranslation(-center) * Matrix3x2.CreateScale(factor) * Matrix3x2.CreateRotation((float)angle) * Matrix3x2.CreateTranslation(nextCenter);
        }
        private void OnRightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            var point = e.GetPosition(this); var entity = Hit(new Vector2((float)point.X, (float)point.Y));
            if (entity == null) return;
            Select(entity); var menu = new MenuFlyout();
            if (entity.Type == PaintEntityType.Text)
            {
                var edit = new MenuFlyoutItem { Text = Strings.Resources.Edit }; edit.Click += (s, args) => BeginEdit(entity); menu.Items.Add(edit);
            }
            var delete = new MenuFlyoutItem { Text = Strings.Resources.Delete }; delete.Click += (s, args) => Remove(entity); menu.Items.Add(delete);
            menu.ShowAt(this, point); e.Handled = true;
        }
    }
}
