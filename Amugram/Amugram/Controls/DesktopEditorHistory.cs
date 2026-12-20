// Copyright (c) Fela Ameghino 2015-2026. GPL-3.0.
// MediaEditorSurface unified history, Unigram 2738a528. Async Mobile media adapters.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Amugram.Controls.DesktopMedia;

namespace Amugram.Controls
{
    internal interface IDesktopMediaHistoryStep
    {
        Task<IDesktopMediaHistoryStep> ApplyAsync();
    }
    internal sealed class DesktopEditorHistory
    {
        private readonly List<object> _undo = new List<object>();
        private readonly List<object> _redo = new List<object>();
        private readonly Action _undoStroke, _redoStroke, _clearStrokeRedo;
        private readonly Action<PaintEntity> _remove;
        private readonly Func<PaintEntity, Task> _restore;
        private bool _stepping;
        internal event EventHandler Changed;
        internal bool CanUndo => !_stepping && _undo.Count > 0;
        internal bool CanRedo => !_stepping && _redo.Count > 0;
        internal DesktopEditorHistory(Action undoStroke, Action redoStroke, Action clearStrokeRedo, Action<PaintEntity> remove, Func<PaintEntity, Task> restore)
        { _undoStroke = undoStroke; _redoStroke = redoStroke; _clearStrokeRedo = clearStrokeRedo; _remove = remove; _restore = restore; }
        internal void Reset() { _undo.Clear(); _redo.Clear(); _clearStrokeRedo(); Changed?.Invoke(this, EventArgs.Empty); }
        internal void StrokeAdded() { if (_stepping) return; _undo.Add(null); _redo.Clear(); Changed?.Invoke(this, EventArgs.Empty); }
        internal void EntityCreated(PaintEntity entity) { if (!_stepping) Record(entity); }
        internal void EntityDeleted(PaintEntity entity) { _undo.Remove(entity); _redo.Remove(entity); Changed?.Invoke(this, EventArgs.Empty); }
        internal void CropChanged(IDesktopMediaHistoryStep previous) { if (!_stepping) Record(previous); }
        private void Record(object entry) { _undo.Add(entry); _redo.Clear(); _clearStrokeRedo(); Changed?.Invoke(this, EventArgs.Empty); }
        internal Task UndoAsync() => MoveAsync(_undo, _redo, false);
        internal Task RedoAsync() => MoveAsync(_redo, _undo, true);
        private async Task MoveAsync(List<object> from, List<object> to, bool redo)
        {
            if (_stepping || from.Count == 0) return;
            var entry = from[from.Count - 1]; from.RemoveAt(from.Count - 1); _stepping = true; Changed?.Invoke(this, EventArgs.Empty);
            try
            {
                if (entry is IDesktopMediaHistoryStep crop) to.Add(await crop.ApplyAsync());
                else if (entry is PaintEntity entity)
                {
                    if (redo) await _restore(entity); else _remove(entity);
                    to.Add(entry);
                }
                else { if (redo) _redoStroke(); else _undoStroke(); to.Add(null); }
            }
            catch { from.Add(entry); throw; }
            finally { _stepping = false; Changed?.Invoke(this, EventArgs.Empty); }
        }
    }
}
