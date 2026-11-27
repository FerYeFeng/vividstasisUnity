using System;

namespace VividUnity
{
    public static class TiltedLaneProjection
    {
        public const double TiltAngle = 65;
        public const double NearWidthScale = 1.8;
        public static double CameraPitch(double angle) => 0;
        public static double RelativeAngle(double angle) => angle-CameraPitch(angle);
        public static double ViewingAngle => 90-RelativeAngle(TiltAngle);
        const double Radians = Math.PI / 180;
        public static double FieldOfView(double angle, double targetY)
        {
            double target=Math.Max(1,Math.Min(179,targetY));
            // Frame the road by its near/far proportions, with room below moving hit lines.
            double convergence = 2.8 / Math.Max(target, 4 * (180-target));
            double height = .88 * (1 + convergence*target) - (target-90)*convergence;
            double distance = Math.Tan(RelativeAngle(angle)*Radians)*height/convergence;
            return 2*Math.Atan(90/distance)/Radians;
        }
        public static double Distance(double fieldOfView) => 90 / Math.Tan(fieldOfView * Radians / 2);
        public static double Stretch(double angle, double fieldOfView, double targetY = 144)
        {
            double relative=RelativeAngle(angle)*Radians;
            double target=Math.Max(1,Math.Min(179,targetY));
            double convergence=2.8 / Math.Max(target,4*(180-target));
            return convergence*Distance(fieldOfView)/Math.Sin(relative);
        }
        public static double ScreenY(double sourceY, double targetY, double angle, double fieldOfView)
        {
            double distance = Distance(fieldOfView);
            double offset = (targetY - sourceY) * Stretch(angle, fieldOfView, targetY);
            double relative=RelativeAngle(angle)*Radians;
            double height = offset * Math.Cos(relative) - (targetY - 90);
            double depth = distance + offset * Math.Sin(relative);
            return 90 - height * distance / depth;
        }
    }
}
