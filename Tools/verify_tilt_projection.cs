using System;
using VividUnity;

public static class VerifyTiltProjection
{
    public static void Main()
    {
        try {
            int checks = 0;
            double angle=TiltedLaneProjection.TiltAngle;
            if(Math.Abs(TiltedLaneProjection.RelativeAngle(angle)+TiltedLaneProjection.ViewingAngle-90)>1e-8 ||
                angle!=65 || TiltedLaneProjection.CameraPitch(angle)!=0)
                throw new Exception("Road must have a stable perspective and upright camera.");
            foreach (double target in new[] {1d, 40d, 90d, 144d, 165d,179d}) {
                double fov=TiltedLaneProjection.FieldOfView(angle,target);
                double stretch=TiltedLaneProjection.Stretch(angle,fov,target);
                double distance=TiltedLaneProjection.Distance(fov);
                if(stretch<=0 || distance-(180-target)*stretch*
                    Math.Sin(TiltedLaneProjection.RelativeAngle(angle)*Math.PI/180)<=0)
                    throw new Exception("Tilted plane folds or crosses the camera.");
                if (Math.Abs(TiltedLaneProjection.ScreenY(target, target, angle, fov) - target) > 1e-8)
                    throw new Exception("Judgement line moved in perspective.");
                if (Math.Abs(TiltedLaneProjection.ScreenY(0, target, angle, fov)-target*.12) > 1e-8)
                    throw new Exception("Distant track edge does not leave space above the road.");
                double previous = -1;
                for (int y = 0; y <= 180; y++) {
                    double projected = TiltedLaneProjection.ScreenY(y, target, angle, fov);
                    if (projected <= previous || double.IsNaN(projected) || double.IsInfinity(projected))
                        throw new Exception("Perspective folds or clips the playable track.");
                    previous = projected; checks++;
                }
                checks += 2;
            }
            double fieldOfView=TiltedLaneProjection.FieldOfView(angle,144);
            double farScale = TiltedLaneProjection.Distance(fieldOfView) /
                (TiltedLaneProjection.Distance(fieldOfView) + 144 *
                    TiltedLaneProjection.Stretch(angle,fieldOfView) * Math.Sin(angle*Math.PI/180));
            if(farScale < .24 || farScale > .28 || TiltedLaneProjection.NearWidthScale < 1.7 ||
                TiltedLaneProjection.NearWidthScale > 1.9)
                throw new Exception("Road lost its wide near edge and narrow distant edge.");
            double upper = TiltedLaneProjection.ScreenY(20, 144, angle, fieldOfView) - TiltedLaneProjection.ScreenY(10, 144, angle, fieldOfView);
            double lower = TiltedLaneProjection.ScreenY(140, 144, angle, fieldOfView) - TiltedLaneProjection.ScreenY(130, 144, angle, fieldOfView);
            if (lower <= upper * 1.5) throw new Exception("Projection has no meaningful perspective foreshortening.");
            Console.WriteLine("PASS: " + (checks+2) + " perspective framing and depth assertions.");
        }
        catch (Exception error) { Console.WriteLine("FAIL: " + error); Environment.ExitCode = 1; }
    }
}
