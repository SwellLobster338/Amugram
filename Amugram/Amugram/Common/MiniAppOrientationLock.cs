using System;
using Windows.Graphics.Display;

namespace Amugram.Common
{
    /// <summary>
    /// Applies Telegram Mini App orientation locking using the current display
    /// orientation and restores the app's previous preference when unlocked.
    /// </summary>
    public sealed class MiniAppOrientationLock : IDisposable
    {
        private DisplayOrientations _previousPreference;
        private bool _hasPreviousPreference;
        private bool _isLocked;

        public bool IsLocked => _isLocked;

        public bool SetLocked(bool locked)
        {
            if (locked == _isLocked)
            {
                return true;
            }

            if (locked)
            {
                var display = DisplayInformation.GetForCurrentView();
                var current = display.CurrentOrientation;
                if (current != DisplayOrientations.Portrait &&
                    current != DisplayOrientations.PortraitFlipped &&
                    current != DisplayOrientations.Landscape &&
                    current != DisplayOrientations.LandscapeFlipped)
                {
                    return false;
                }

                _previousPreference = DisplayInformation.AutoRotationPreferences;
                _hasPreviousPreference = true;
                try
                {
                    DisplayInformation.AutoRotationPreferences = current;
                    _isLocked = true;
                    return true;
                }
                catch
                {
                    _hasPreviousPreference = false;
                    return false;
                }
            }

            RestorePreference();
            return true;
        }

        private void RestorePreference()
        {
            if (_hasPreviousPreference)
            {
                try
                {
                    DisplayInformation.AutoRotationPreferences = _previousPreference;
                }
                catch
                {
                    // Best effort during navigation or view teardown.
                }
            }

            _hasPreviousPreference = false;
            _isLocked = false;
        }

        public void Dispose()
        {
            RestorePreference();
        }
    }
}
