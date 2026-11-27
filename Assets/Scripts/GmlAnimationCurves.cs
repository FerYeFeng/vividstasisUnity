using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace VividUnity
{
    [Serializable] public sealed class GmlResourceName { public string Content; }
    [Serializable] public sealed class GmlAnimationLibrary { public GmlAnimationCurve[] curves; }
    [Serializable] public sealed class GmlAnimationCurve
    {
        public GmlResourceName Name;
        public GmlAnimationChannel[] Channels;
    }
    [Serializable] public sealed class GmlAnimationChannel
    {
        public GmlResourceName Name;
        public int Curve, Iterations;
        public GmlAnimationPoint[] Points;
    }
    [Serializable] public sealed class GmlAnimationPoint
    {
        public double X, Value, BezierX0, BezierY0, BezierX1, BezierY1;
    }
    public sealed partial class GmlRuntime
    {
        readonly Dictionary<string, double> animationIds = new Dictionary<string, double>();
        readonly Dictionary<double, Dictionary<string, object>> animationCurves = new Dictionary<double, Dictionary<string, object>>();
        public void LoadAnimationCurves(GmlAnimationCurve[] curves)
        {
            for (int i = 0; i < curves.Length; i++)
            {
                var source = curves[i];
                animationIds[source.Name.Content] = i;
                animationCurves[i] = new Dictionary<string, object> {
                    {"name",source.Name.Content}, {"channels",source.Channels.Select(channel => (object)new Dictionary<string,object> {
                        {"name",channel.Name.Content},{"type",(double)channel.Curve},{"iterations",(double)channel.Iterations},
                        {"points",channel.Points.Select(point => (object)new Dictionary<string,object> {
                            {"posx",point.X},{"value",point.Value},{"th0",point.BezierX0},{"tv0",point.BezierY0},
                            {"th1",point.BezierX1},{"tv1",point.BezierY1}
                        }).ToList()}
                    }).ToList()}
                };
            }
        }
        object Curve(object reference)
        {
            if (reference is Dictionary<string, object>) return reference;
            double id;
            if (reference is string name) {
                if (!animationIds.TryGetValue(name,out id)) throw new InvalidOperationException("Unknown original animation curve: "+name);
            }
            else id = Number(reference);
            if (!animationCurves.TryGetValue(id,out var curve)) throw new InvalidOperationException("Unknown original animation curve ID: "+id);
            return curve;
        }
        static double Cubic(double a,double b,double c,double d,double t)
        {
            double u = 1-t;
            return u*u*u*a+3*u*u*t*b+3*u*t*t*c+t*t*t*d;
        }
        public static double EvaluateAnimationChannel(object channel,double position)
        {
            var points = Member(channel,"points") as List<object>;
            if (points == null || points.Count == 0) return 0;
            double x = Math.Max(Number(Member(points[0],"posx")),
                Math.Min(Number(Member(points[points.Count-1],"posx")),position));
            if (x <= Number(Member(points[0],"posx"))) return Number(Member(points[0],"value"));
            int index = 1;
            while (index < points.Count-1 && Number(Member(points[index],"posx")) < x) index++;
            object p = points[index-1], q = points[index];
            double x0 = Number(Member(p,"posx")), x1 = Number(Member(q,"posx"));
            double y0 = Number(Member(p,"value")), y1 = Number(Member(q,"value"));
            if (x1 <= x0) return y1;
            int type = (int)Number(Member(channel,"type"));
            if (type == 0) return y0+(y1-y0)*(x-x0)/(x1-x0);
            if (type != 2) throw new NotSupportedException("Original animation curve interpolation type "+type);
            double bx = x0+Number(Member(p,"th1")), by = y0+Number(Member(p,"tv1"));
            double cx = x1+Number(Member(q,"th0")), cy = y1+Number(Member(q,"tv0"));
            int iterations = Math.Max(1,(int)Number(Member(channel,"iterations")));
            double previousX=x0, previousY=y0;
            for (int sample=1;sample<=iterations;sample++) {
                double t = sample/(double)iterations;
                double nextX = Cubic(x0,bx,cx,x1,t), nextY = Cubic(y0,by,cy,y1,t);
                if (nextX >= x) return nextX == previousX ? nextY :
                    previousY+(nextY-previousY)*(x-previousX)/(nextX-previousX);
                previousX=nextX; previousY=nextY;
            }
            return y1;
        }
        void SetupAnimationCurveNatives()
        {
            Register("animcurve_get",a => Curve(a[0]));
            Register("animcurve_get_channel",a => {
                var channels = Member(Curve(a[0]),"channels") as List<object>;
                int index = a[1] is string name ? channels.FindIndex(c => String(Member(c,"name"))==name) : (int)Arg(a,1);
                if (index < 0 || index >= channels.Count) throw new ArgumentOutOfRangeException("Original animation curve channel");
                return channels[index];
            });
            Register("animcurve_channel_evaluate",a => EvaluateAnimationChannel(a[0],Arg(a,1)));
        }
    }
}
