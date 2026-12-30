// Offline normal-frame export host for the original GPL-3.0 LottieGen icons.
// These small stand-ins never ship in the app and never invoke Windows APIs.
// They execute the pinned generated geometry, transforms and brush definitions.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Text;
using Windows.UI.Composition;

namespace Windows.Foundation.Metadata { public static class ApiInformation { public static bool IsApiContractPresent(string name, ushort version) => true; } }
namespace Windows.Graphics { public interface IGeometrySource2D { } }
namespace Windows.Graphics.Effects { public interface IGraphicsEffect { } }
namespace Windows.UI
{
    public struct Color
    {
        public byte A, R, G, B;
        public static Color FromArgb(byte a, byte r, byte g, byte b) => new Color { A=a, R=r, G=g, B=b };
    }
}
namespace Microsoft.UI.Xaml.Controls
{
    public interface IAnimatedVisual : IDisposable { Visual RootVisual { get; } Vector2 Size { get; } TimeSpan Duration { get; } }
    public interface IAnimatedVisual2 : IAnimatedVisual { void CreateAnimations(); void DestroyAnimations(); }
    public interface IAnimatedVisualSource { }
    public interface IAnimatedVisualSource2 { }
}
namespace Microsoft.Graphics.Canvas
{
    public enum CanvasComposite { DestinationIn }
}
namespace Microsoft.Graphics.Canvas.Effects
{
    public sealed class CompositeEffect : Windows.Graphics.Effects.IGraphicsEffect
    {
        public string Name;
        public Microsoft.Graphics.Canvas.CanvasComposite Mode;
        public List<object> Sources { get; } = new List<object>();
    }
}
namespace Microsoft.Graphics.Canvas.Geometry
{
    public enum CanvasFigureLoop { Open, Closed }
    public enum CanvasFilledRegionDetermination { Winding, Alternate }
    public sealed class CanvasPathBuilder : IDisposable
    {
        internal readonly StringBuilder Path = new StringBuilder();
        internal CanvasFilledRegionDetermination Rule;
        public CanvasPathBuilder(object creator) { }
        public void SetFilledRegionDetermination(CanvasFilledRegionDetermination rule) { Rule = rule; }
        public void BeginFigure(Vector2 point) { Path.Append("M").Append(IconSnapshot.Number(point.X)).Append(',').Append(IconSnapshot.Number(point.Y)); }
        public void AddLine(Vector2 point) { Path.Append("L").Append(IconSnapshot.Number(point.X)).Append(',').Append(IconSnapshot.Number(point.Y)); }
        public void AddCubicBezier(Vector2 first, Vector2 second, Vector2 end)
        {
            Path.Append("C").Append(IconSnapshot.Number(first.X)).Append(',').Append(IconSnapshot.Number(first.Y)).Append(' ')
                .Append(IconSnapshot.Number(second.X)).Append(',').Append(IconSnapshot.Number(second.Y)).Append(' ')
                .Append(IconSnapshot.Number(end.X)).Append(',').Append(IconSnapshot.Number(end.Y));
        }
        public void EndFigure(CanvasFigureLoop loop) { if (loop == CanvasFigureLoop.Closed) Path.Append('Z'); }
        public void Dispose() { }
    }
    public sealed class CanvasGeometry : Windows.Graphics.IGeometrySource2D, IDisposable
    {
        internal string Path;
        internal CanvasFilledRegionDetermination Rule;
        public static CanvasGeometry CreatePath(CanvasPathBuilder builder) => new CanvasGeometry { Path = builder.Path.ToString(), Rule = builder.Rule };
        public static CanvasGeometry CreateGroup(object creator, CanvasGeometry[] items, CanvasFilledRegionDetermination rule = CanvasFilledRegionDetermination.Winding)
            => new CanvasGeometry { Path = string.Concat(items.Select(item => item.Path)), Rule = rule };
        public void Dispose() { }
    }
}
namespace Windows.UI.Composition
{
    public enum CompositionBorderMode { Soft }
    public enum CompositionColorSpace { Rgb }
    public enum CompositionMappingMode { Absolute }
    public enum CompositionStrokeCap { Flat, Square, Round }
    public enum CompositionStrokeLineJoin { Miter, Bevel, Round }
    public class CompositionObject : IDisposable
    {
        private CompositionPropertySet _properties;
        public CompositionPropertySet Properties => _properties ?? (_properties = new CompositionPropertySet());
        public Compositor Compositor => new Compositor();
        public string Comment;
        public void StartAnimation(string name, CompositionAnimation animation, AnimationController controller = null)
        {
            if (animation is ExpressionAnimation) return;
            if (animation.Initial == null) return;
            var initial = animation.Initial is SnapshotExpression expression ? new SnapshotExpressionParser(expression.Text,animation.References).Evaluate() : animation.Initial;
            if (this is CompositionPropertySet set) { set.Values[name] = initial; return; }
            SetPart(this,name.Split('.'),0,initial);
        }
        private static void SetPart(object target,string[] parts,int index,object value)
        {
            var field=target.GetType().GetField(parts[index]);var property=target.GetType().GetProperty(parts[index]);
            if(field==null&&property==null)throw new NotSupportedException("Unmapped animation target "+target.GetType().Name+"."+string.Join(".",parts));
            object current=index==parts.Length-1?value:field!=null?field.GetValue(target):property.GetValue(target);
            if(index<parts.Length-1)SetPart(current,parts,index+1,value);
            if(field!=null)field.SetValue(target,current);else property.SetValue(target,current);
        }
        public void StopAnimation(string name) { }
        public AnimationController TryGetAnimationController(string name) => new AnimationController();
        public void Dispose() { }
    }
    public sealed class CompositionPropertySet : CompositionObject
    {
        internal readonly Dictionary<string,object> Values = new Dictionary<string,object>();
        public void InsertScalar(string name, float value) { Values[name]=value; }
        public void InsertVector2(string name, Vector2 value) { Values[name]=value; }
        public void InsertVector3(string name, Vector3 value) { Values[name]=value; }
    }
    public class Visual : CompositionObject
    {
        public Vector3 Offset, CenterPoint;
        public Vector3 Scale = Vector3.One;
        public Vector2 Size;
        public float Opacity = 1, RotationAngleInDegrees;
        public CompositionBorderMode BorderMode;
    }
    public sealed class VisualCollection : List<Visual>
    {
        public void InsertAtTop(Visual visual) => Add(visual);
        public void InsertAtBottom(Visual visual) => Insert(0, visual);
    }
    public class ContainerVisual : Visual { public VisualCollection Children { get; } = new VisualCollection(); }
    public sealed class ShapeVisual : ContainerVisual { public List<CompositionShape> Shapes { get; } = new List<CompositionShape>(); }
    public sealed class SpriteVisual : ContainerVisual { public CompositionBrush Brush; }
    public class CompositionShape : CompositionObject
    {
        public Vector2 Offset, CenterPoint;
        public Vector2 Scale = Vector2.One;
        public Matrix3x2 TransformMatrix = Matrix3x2.Identity;
        public float RotationAngleInDegrees;
    }
    public sealed class CompositionContainerShape : CompositionShape { public List<CompositionShape> Shapes { get; } = new List<CompositionShape>(); }
    public sealed class CompositionSpriteShape : CompositionShape
    {
        public CompositionGeometry Geometry;
        public CompositionBrush FillBrush, StrokeBrush;
        public float StrokeThickness = 1, StrokeMiterLimit;
        public CompositionStrokeCap StrokeStartCap, StrokeEndCap, StrokeDashCap;
        public CompositionStrokeLineJoin StrokeLineJoin;
    }
    public class CompositionGeometry : CompositionObject { public float TrimStart, TrimEnd = 1, TrimOffset; }
    public sealed class CompositionPath { public Windows.Graphics.IGeometrySource2D Geometry; public CompositionPath(Windows.Graphics.IGeometrySource2D value) { Geometry=value; } }
    public sealed class CompositionPathGeometry : CompositionGeometry { public CompositionPath Path; }
    public class CompositionBrush : CompositionObject { }
    public sealed class CompositionColorBrush : CompositionBrush { public Windows.UI.Color Color; }
    public sealed class CompositionColorGradientStop : CompositionObject { public float Offset; public Windows.UI.Color Color; }
    public sealed class CompositionLinearGradientBrush : CompositionBrush
    {
        public List<CompositionColorGradientStop> ColorStops { get; } = new List<CompositionColorGradientStop>();
        public Vector2 StartPoint, EndPoint;
        public CompositionMappingMode MappingMode;
        public CompositionColorSpace InterpolationColorSpace;
    }
    public sealed class CompositionVisualSurface : CompositionObject { public Visual SourceVisual; public Vector2 SourceOffset, SourceSize; }
    public sealed class CompositionSurfaceBrush : CompositionBrush { public CompositionVisualSurface Surface; }
    public sealed class CompositionEffectSourceParameter { public string Name; public CompositionEffectSourceParameter(string name) { Name=name; } }
    public sealed class CompositionEffectFactory : CompositionObject
    {
        internal Windows.Graphics.Effects.IGraphicsEffect Effect;
        public CompositionEffectBrush CreateBrush() => new CompositionEffectBrush { Effect=Effect };
    }
    public sealed class CompositionEffectBrush : CompositionBrush
    {
        internal Windows.Graphics.Effects.IGraphicsEffect Effect;
        internal readonly Dictionary<string,CompositionBrush> Sources = new Dictionary<string,CompositionBrush>();
        public void SetSourceParameter(string name, CompositionBrush value) { Sources[name]=value; }
    }
    public class CompositionEasingFunction : CompositionObject { }
    public sealed class CubicBezierEasingFunction : CompositionEasingFunction { }
    public sealed class StepEasingFunction : CompositionEasingFunction { public bool IsFinalStepSingleFrame, IsInitialStepSingleFrame; public int StepCount, FinalStep; }
    public class CompositionAnimation : CompositionObject
    {
        internal object Initial;
        internal readonly Dictionary<string,CompositionObject> References = new Dictionary<string,CompositionObject>();
        private float _first = float.PositiveInfinity;
        public TimeSpan Duration;
        public void SetReferenceParameter(string name, CompositionObject value) { References[name]=value; }
        public void SetScalarParameter(string name, float value) { }
        public void ClearAllParameters() { References.Clear(); }
        protected void Key(float progress, object value) { if (progress < _first) { _first=progress; Initial=value; } }
        public void InsertExpressionKeyFrame(float progress, string expression, CompositionEasingFunction easing = null)
        { Key(progress,new SnapshotExpression { Text=expression }); }
    }
    public sealed class ScalarKeyFrameAnimation : CompositionAnimation { public void InsertKeyFrame(float p, float v, CompositionEasingFunction e = null) => Key(p,v); }
    public sealed class Vector2KeyFrameAnimation : CompositionAnimation { public void InsertKeyFrame(float p, Vector2 v, CompositionEasingFunction e = null) => Key(p,v); }
    public sealed class ColorKeyFrameAnimation : CompositionAnimation { public CompositionColorSpace InterpolationColorSpace; public void InsertKeyFrame(float p, Windows.UI.Color v, CompositionEasingFunction e = null) => Key(p,v); }
    public sealed class PathKeyFrameAnimation : CompositionAnimation { public void InsertKeyFrame(float p, CompositionPath v, CompositionEasingFunction e = null) => Key(p,v); }
    public sealed class ExpressionAnimation : CompositionAnimation
    {
        public string Expression;
    }
    public sealed class AnimationController : CompositionObject { public void Pause() { } }
    public sealed class Compositor
    {
        public ContainerVisual CreateContainerVisual() => new ContainerVisual();
        public ShapeVisual CreateShapeVisual() => new ShapeVisual();
        public SpriteVisual CreateSpriteVisual() => new SpriteVisual();
        public CompositionContainerShape CreateContainerShape() => new CompositionContainerShape();
        public CompositionSpriteShape CreateSpriteShape(CompositionGeometry geometry = null) => new CompositionSpriteShape { Geometry=geometry };
        public CompositionPathGeometry CreatePathGeometry(CompositionPath path = null) => new CompositionPathGeometry { Path=path };
        public CompositionColorBrush CreateColorBrush(Windows.UI.Color color = default) => new CompositionColorBrush { Color=color };
        public CompositionColorGradientStop CreateColorGradientStop(float offset, Windows.UI.Color color) => new CompositionColorGradientStop { Offset=offset, Color=color };
        public CompositionLinearGradientBrush CreateLinearGradientBrush() => new CompositionLinearGradientBrush();
        public CompositionVisualSurface CreateVisualSurface() => new CompositionVisualSurface();
        public CompositionSurfaceBrush CreateSurfaceBrush(CompositionVisualSurface surface) => new CompositionSurfaceBrush { Surface=surface };
        public CompositionEffectFactory CreateEffectFactory(Windows.Graphics.Effects.IGraphicsEffect effect) => new CompositionEffectFactory { Effect=effect };
        public ScalarKeyFrameAnimation CreateScalarKeyFrameAnimation() => new ScalarKeyFrameAnimation();
        public Vector2KeyFrameAnimation CreateVector2KeyFrameAnimation() => new Vector2KeyFrameAnimation();
        public ColorKeyFrameAnimation CreateColorKeyFrameAnimation() => new ColorKeyFrameAnimation();
        public PathKeyFrameAnimation CreatePathKeyFrameAnimation() => new PathKeyFrameAnimation();
        public AnimationController CreateAnimationController() => new AnimationController();
        public ExpressionAnimation CreateExpressionAnimation(string expression = null) => new ExpressionAnimation { Expression=expression };
        public CubicBezierEasingFunction CreateCubicBezierEasingFunction(Vector2 first, Vector2 second) => new CubicBezierEasingFunction();
        public StepEasingFunction CreateStepEasingFunction() => new StepEasingFunction();
    }
}

public sealed class SnapshotExpression { public string Text; }
public sealed class SnapshotExpressionParser
{
    private readonly string _text;
    private readonly Dictionary<string,CompositionObject> _references;
    private int _position;
    private struct Value
    {
        public float Scalar; public Vector2 Vector; public bool IsVector;
        public static Value S(float v) => new Value { Scalar=v };
        public static Value V(Vector2 v) => new Value { Vector=v, IsVector=true };
    }
    public SnapshotExpressionParser(string text,Dictionary<string,CompositionObject> references) { _text=text;_references=references; }
    public object Evaluate()
    {
        var value=Sum();Space();if(_position!=_text.Length)throw new NotSupportedException("Unparsed icon expression: "+_text.Substring(_position));
        return value.IsVector?(object)value.Vector:value.Scalar;
    }
    private void Space(){while(_position<_text.Length&&char.IsWhiteSpace(_text[_position]))_position++;}
    private bool Take(char token){Space();if(_position<_text.Length&&_text[_position]==token){_position++;return true;}return false;}
    private Value Sum()
    {
        var left=Product();while(true){if(Take('+')){var right=Product();left=left.IsVector?Value.V(left.Vector+right.Vector):Value.S(left.Scalar+right.Scalar);}else if(Take('-')){var right=Product();left=left.IsVector?Value.V(left.Vector-right.Vector):Value.S(left.Scalar-right.Scalar);}else return left;}
    }
    private Value Product()
    {
        var left=Atom();while(true)
        {
            if(Take('*')){var right=Atom();left=left.IsVector?Value.V(left.Vector*(right.IsVector?right.Vector:new Vector2(right.Scalar))):right.IsVector?Value.V(right.Vector*left.Scalar):Value.S(left.Scalar*right.Scalar);}
            else if(Take('/')){var right=Atom();if(right.IsVector)throw new NotSupportedException("Vector divisor");left=left.IsVector?Value.V(left.Vector/right.Scalar):Value.S(left.Scalar/right.Scalar);}
            else return left;
        }
    }
    private Value Atom()
    {
        Space();if(Take('-')){var value=Atom();return value.IsVector?Value.V(-value.Vector):Value.S(-value.Scalar);}if(Take('+'))return Atom();
        if(Take('(')){var value=Sum();if(!Take(')'))throw new FormatException(_text);return value;}
        int start=_position;
        if(_position<_text.Length&&(char.IsDigit(_text[_position])||_text[_position]=='.'))
        {
            while(_position<_text.Length&&(char.IsDigit(_text[_position])||_text[_position]=='.'||_text[_position]=='E'||_text[_position]=='e'||((_text[_position]=='-'||_text[_position]=='+')&&_position>start&&(_text[_position-1]=='e'||_text[_position-1]=='E'))))_position++;
            return Value.S(float.Parse(_text.Substring(start,_position-start),CultureInfo.InvariantCulture));
        }
        while(_position<_text.Length&&(char.IsLetterOrDigit(_text[_position])||_text[_position]=='_'||_text[_position]=='.'))_position++;
        var name=_text.Substring(start,_position-start);
        if(Take('('))
        {
            var args=new List<Value>();if(!Take(')')){do{args.Add(Sum());}while(Take(','));if(!Take(')'))throw new FormatException(_text);}
            if(name=="Vector2")return Value.V(new Vector2(args[0].Scalar,args.Count>1?args[1].Scalar:args[0].Scalar));
            if(name=="Square")return Value.S(args[0].Scalar*args[0].Scalar);
            if(name=="Pow")return Value.S((float)Math.Pow(args[0].Scalar,args[1].Scalar));
            throw new NotSupportedException("Unknown icon expression function "+name);
        }
        var split=name.Split('.');
        if(split.Length==2&&_references.TryGetValue(split[0],out CompositionObject reference))
        {
            var values=reference is CompositionPropertySet set?set.Values:reference.Properties.Values;
            if(values.TryGetValue(split[1],out object current)&&current is float scalar)return Value.S(scalar);
        }
        throw new NotSupportedException("Unknown icon expression variable "+name);
    }
}

public sealed class IconSnapshot
{
    private readonly StringBuilder _definitions = new StringBuilder();
    private int _next;
    public static string Number(float value) => value.ToString("0.######", CultureInfo.InvariantCulture);
    private static string Color(Windows.UI.Color color) => "#" + color.R.ToString("X2") + color.G.ToString("X2") + color.B.ToString("X2");
    private static Matrix3x2 Transform(Vector2 offset, Vector2 center, Vector2 scale, float rotation, Matrix3x2 matrix)
        => matrix * Matrix3x2.CreateScale(scale,center) * Matrix3x2.CreateRotation(rotation * (float)Math.PI / 180,center) * Matrix3x2.CreateTranslation(offset);
    private static string Matrix(Matrix3x2 value) => "matrix(" + string.Join(" ",new[]{value.M11,value.M12,value.M21,value.M22,value.M31,value.M32}.Select(Number)) + ")";
    private string Paint(CompositionBrush brush)
    {
        if (brush == null) return "none";
        if (brush is CompositionColorBrush solid)
            return Color(solid.Color);
        if (brush is CompositionLinearGradientBrush gradient)
        {
            var id="g" + ++_next;
            _definitions.Append("<linearGradient id=\"").Append(id).Append("\" gradientUnits=\"userSpaceOnUse\" x1=\"").Append(Number(gradient.StartPoint.X)).Append("\" y1=\"").Append(Number(gradient.StartPoint.Y)).Append("\" x2=\"").Append(Number(gradient.EndPoint.X)).Append("\" y2=\"").Append(Number(gradient.EndPoint.Y)).Append("\">");
            foreach(var stop in gradient.ColorStops) _definitions.Append("<stop offset=\"").Append(Number(stop.Offset)).Append("\" stop-color=\"").Append(Color(stop.Color)).Append("\" stop-opacity=\"").Append(Number(stop.Color.A/255f)).Append("\"/>");
            _definitions.Append("</linearGradient>");return "url(#"+id+")";
        }
        throw new NotSupportedException("Cannot paint brush " + brush.GetType().Name);
    }
    private string Shape(CompositionShape shape)
    {
        var matrix=Transform(shape.Offset,shape.CenterPoint,shape.Scale,shape.RotationAngleInDegrees,shape.TransformMatrix);
        string content;
        if(shape is CompositionContainerShape container) content=string.Concat(container.Shapes.Select(Shape));
        else if(shape is CompositionSpriteShape sprite)
        {
            if(!(sprite.Geometry is CompositionPathGeometry geometry) || !(geometry.Path.Geometry is Microsoft.Graphics.Canvas.Geometry.CanvasGeometry path)) throw new NotSupportedException("Non-path source geometry");
            var trim=geometry.TrimEnd-geometry.TrimStart;
            var dash=trim<1 ? " pathLength=\"1\" stroke-dasharray=\""+Number(Math.Max(0,trim))+" "+Number(1-Math.Max(0,trim))+"\" stroke-dashoffset=\""+Number(-geometry.TrimStart-geometry.TrimOffset)+"\"" : "";
            var fillAlpha=sprite.FillBrush is CompositionColorBrush fillSolid ? fillSolid.Color.A/255f : 1;
            var strokeAlpha=sprite.StrokeBrush is CompositionColorBrush strokeSolid ? strokeSolid.Color.A/255f : 1;
            content="<path d=\""+path.Path+"\" fill-rule=\""+(path.Rule==Microsoft.Graphics.Canvas.Geometry.CanvasFilledRegionDetermination.Alternate?"evenodd":"nonzero")+"\" fill=\""+Paint(sprite.FillBrush)+"\" fill-opacity=\""+Number(fillAlpha)+"\" stroke=\""+(trim<=0?"none":Paint(sprite.StrokeBrush))+"\" stroke-opacity=\""+Number(strokeAlpha)+"\" stroke-width=\""+Number(sprite.StrokeThickness)+"\" stroke-linecap=\""+(sprite.StrokeStartCap==CompositionStrokeCap.Round?"round":"butt")+"\" stroke-linejoin=\""+(sprite.StrokeLineJoin==CompositionStrokeLineJoin.Round?"round":"miter")+"\""+dash+"/>";
        }
        else throw new NotSupportedException("Cannot paint shape "+shape.GetType().Name);
        return "<g transform=\""+Matrix(matrix)+"\">"+content+"</g>";
    }
    private string Surface(CompositionSurfaceBrush brush)
    {
        var surface=brush.Surface;
        return "<g transform=\"translate("+Number(-surface.SourceOffset.X)+" "+Number(-surface.SourceOffset.Y)+")\">"+Visual(surface.SourceVisual)+"</g>";
    }
    private string BrushContent(CompositionBrush brush, Vector2 size)
    {
        if(brush is CompositionSurfaceBrush surface) return Surface(surface);
        if(brush is CompositionEffectBrush effect)
        {
            var composite=effect.Effect as Microsoft.Graphics.Canvas.Effects.CompositeEffect;
            if(composite==null || composite.Sources.Count!=2) throw new NotSupportedException("Unknown source effect");
            var first=(CompositionEffectSourceParameter)composite.Sources[0];var second=(CompositionEffectSourceParameter)composite.Sources[1];
            var paint=BrushContent(effect.Sources[first.Name],size);var mask=BrushContent(effect.Sources[second.Name],size);var id="m"+ ++_next;
            _definitions.Append("<mask id=\"").Append(id).Append("\" maskUnits=\"userSpaceOnUse\" style=\"mask-type:alpha\">").Append(mask).Append("</mask>");
            return "<g mask=\"url(#"+id+")\">"+paint+"</g>";
        }
        var alpha=brush is CompositionColorBrush solid?solid.Color.A/255f:1;
        return "<rect width=\""+Number(size.X)+"\" height=\""+Number(size.Y)+"\" fill=\""+Paint(brush)+"\" fill-opacity=\""+Number(alpha)+"\"/>";
    }
    private string Visual(Visual visual)
    {
        string content="";
        if(visual is ShapeVisual shape) content+=string.Concat(shape.Shapes.Select(Shape));
        if(visual is SpriteVisual sprite) content+=BrushContent(sprite.Brush,sprite.Size);
        if(visual is ContainerVisual container) content+=string.Concat(container.Children.Select(Visual));
        var matrix=Transform(new Vector2(visual.Offset.X,visual.Offset.Y),new Vector2(visual.CenterPoint.X,visual.CenterPoint.Y),new Vector2(visual.Scale.X,visual.Scale.Y),visual.RotationAngleInDegrees,Matrix3x2.Identity);
        return "<g transform=\""+Matrix(matrix)+"\" opacity=\""+Number(visual.Opacity)+"\">"+content+"</g>";
    }
    public static string Export(Assembly assembly,string name)
    {
        var type=assembly.GetType("Telegram.Assets.Icons."+name,true);var source=Activator.CreateInstance(type,true);
        var method=type.GetMethod("TryCreateAnimatedVisual",new[]{typeof(Compositor)});
        var visual=(Microsoft.UI.Xaml.Controls.IAnimatedVisual)method.Invoke(source,new object[]{new Compositor()});
        if(visual==null) throw new InvalidOperationException("Source did not create icon "+name);
        if(visual is Microsoft.UI.Xaml.Controls.IAnimatedVisual2 animated) animated.CreateAnimations();
        var exporter=new IconSnapshot();var content=exporter.Visual(visual.RootVisual);
        var result="<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 "+Number(visual.Size.X)+" "+Number(visual.Size.Y)+"\"><defs>"+exporter._definitions+"</defs>"+content+"</svg>";
        visual.Dispose();return result;
    }
}
