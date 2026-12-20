// Copyright (c) Fela Ameghino 2015-2026. GPL-3.0.
// ImageHelper.GetOrientationMatrix, Unigram 2738a528; C# 7.3 adapter.
using System;
using System.Numerics;

namespace Amugram.Controls
{
    public enum DesktopImageRotation { None, Clockwise90Degrees, Clockwise180Degrees, Clockwise270Degrees }
    public enum DesktopImageFlip { None, Horizontal, Vertical }
    public static class DesktopImageOrientation
    {
        public static T Clamp<T>(T value, T minimum, T maximum) where T : IComparable<T>
            => value.CompareTo(minimum) < 0 ? minimum : value.CompareTo(maximum) > 0 ? maximum : value;

        public static Matrix3x2 GetMatrix(DesktopImageRotation rotation, DesktopImageFlip flip, float width, float height)
        {
            var matrix = flip == DesktopImageFlip.Horizontal ? new Matrix3x2(-1, 0, 0, 1, width, 0)
                : flip == DesktopImageFlip.Vertical ? new Matrix3x2(1, 0, 0, -1, 0, height) : Matrix3x2.Identity;
            switch (rotation)
            {
                case DesktopImageRotation.Clockwise90Degrees: return matrix * new Matrix3x2(0, 1, -1, 0, height, 0);
                case DesktopImageRotation.Clockwise180Degrees: return matrix * new Matrix3x2(-1, 0, 0, -1, width, height);
                case DesktopImageRotation.Clockwise270Degrees: return matrix * new Matrix3x2(0, -1, 1, 0, 0, width);
                default: return matrix;
            }
        }
    }
}
