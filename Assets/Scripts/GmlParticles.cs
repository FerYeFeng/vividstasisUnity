using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace VividUnity
{
    public sealed partial class GmlRuntime
    {
        public sealed class Particle
        {
            public double x, y, vx, vy, rotation, vr, sx, sy, alpha, frame, color;
        }
        public sealed class ParticleGroup
        {
            public string texture;
            public int kind;
            public double depth;
            public readonly List<Particle> particles = new List<Particle>();
        }
        readonly Dictionary<int, ParticleGroup> particleGroups = new Dictionary<int, ParticleGroup>();
        readonly ParticleGroup hitSquares = new ParticleGroup { texture = "sp_pixel", depth = -375 };
        readonly ParticleGroup hitDiamonds = new ParticleGroup { texture = "pt_diamonddust", depth = -375 };
        readonly ParticleGroup backgroundFast = new ParticleGroup { texture = "pt_diamonddust", depth = 800 };
        readonly ParticleGroup backgroundSlow = new ParticleGroup { texture = "pt_diamonddust", depth = 800 };
        bool UsesRoomBackgroundParticles => room == "scene_gameplay_plaudite";
        double particleTimer;
        public bool ReplaceHitParticles;
        int particleId;
        void SetupParticleNatives()
        {
            Register("particle_system_create", a =>
            {
                int id = ++particleId;
                particleGroups[id] = new ParticleGroup { kind=(int)Arg(a,0), texture = Arg(a, 0) == 1 ? "pt_diamonddust" : "pt_square" };
                return (double)id;
            });
            Register("particle_system_add_particle", a =>
            {
                if (particleGroups.TryGetValue((int)Arg(a, 0), out var group))
                    group.particles.Add(new Particle { x = Arg(a, 1), y = Arg(a, 2), vx = Arg(a, 3), vy = Arg(a, 4),
                        rotation = Arg(a, 5), vr = Arg(a, 6), sx = Arg(a, 7), sy = Arg(a, 8),
                        alpha = Arg(a, 9), frame = Arg(a, 10), color = Arg(a, 11) });
                return null;
            });
            Register("particle_system_add_alpha", a => { if (particleGroups.TryGetValue((int)Arg(a, 0), out var group)) {
                foreach (var p in group.particles) p.alpha += Arg(a, 1);
                group.particles.RemoveAll(p => group.kind==5 ? p.alpha>=1.33704 : p.alpha<=0); } return null; });
            Register("particle_system_add_scale", a => { if (particleGroups.TryGetValue((int)Arg(a, 0), out var group))
                foreach (var p in group.particles) { p.sx += Arg(a, 1); p.sy += Arg(a, 2); } return null; });
            Register("particle_system_add_position", a => { if (particleGroups.TryGetValue((int)Arg(a, 0), out var group))
                foreach (var p in group.particles) { p.x += Arg(a, 1); p.y += Arg(a, 2); } return null; });
            Register("particle_system_add_speed", a => { if (particleGroups.TryGetValue((int)Arg(a, 0), out var group))
                foreach (var p in group.particles) { p.x += p.vx * Arg(a, 1); p.y += p.vy * Arg(a, 1); }
                return null; });
            Register("particle_system_draw", a => { if (particleGroups.TryGetValue((int)Arg(a, 0), out var group)) {
                group.texture = TextArg(a, 1); group.depth = drawingDepth; EmitParticles(group); } return null; });
            Register("particle_system_cull", a => { if (particleGroups.TryGetValue((int)Arg(a, 0), out var group))
                group.particles.RemoveAll(p => p.x < Arg(a, 1) || p.y < Arg(a, 2) || p.x > Arg(a, 3) || p.y > Arg(a, 4));
                return null; });
            Register("particle_system_destroy", a => { particleGroups.Remove((int)Arg(a, 0)); return null; });
            Register("particle_system_set_color", a => {
                if (particleGroups.TryGetValue((int)Arg(a,0),out var group))
                    foreach(var p in group.particles) p.color=Arg(a,1);
                return null; });
            Register("particle_system_add_rotation_speed", a => {
                if (particleGroups.TryGetValue((int)Arg(a,0), out var group))
                    foreach (var p in group.particles) p.rotation += p.vr * Arg(a,1);
                return null; });
            Register("particle_system_remove", a => {
                if (particleGroups.TryGetValue((int)Arg(a,0), out var group))
                    group.particles.RemoveAll(p => p.x >= Arg(a,1) && p.x <= Arg(a,3) && p.y >= Arg(a,2) && p.y <= Arg(a,4));
                return null; });
        }
        public void Hit(Note note, Judge judge, HitVisual visual, bool mirror)
        {
            if (ReplaceHitParticles) return;
            int lane = mirror ? note.Wide ? 2 - note.lane : 3 - note.lane : note.lane;
            double x = note.Wide ? 137 + lane * 23 : 126 + lane * 23;
            double targetY = 144 - Mod("driven") * Number(Member(cc, "bps")) * Mod("scrollspeed", 3) * Mod("velocity", 1) * 22;
            double color = judge <= Judge.Critical ? 65535 : judge == Judge.Great ? 65280 : judge == Judge.Good ? 16776960 : 255;
            if ((visual & HitVisual.Indicator) != 0)
            {
                var rect = new GmlObject { type = note.Wide ? "wide-indicator" : "chip-indicator" };
                rect["x"] = x; rect["y"] = targetY; rect["age"] = 0d; rect["color"] = color;
                indicators.Add(rect);
            }
            if ((visual & HitVisual.Squares) != 0)
                foreach (double position in note.Wide ? new[] { x - 22, x, x + 22 } : new[] { x - 11, x + 11 })
                    for (int i = 0; i < 7; i++)
                        hitSquares.particles.Add(new Particle { x = position, y = targetY, vx = (random.NextDouble() * 2 - 1) * .75,
                            vy = (random.NextDouble() * 2 - 1) * .4, rotation = 45, sx = 2, sy = 2,
                            alpha = 1, frame = (int)judge, color = 16777215 });
            if ((visual & HitVisual.Diamonds) != 0)
            {
                if (!note.Wide)
                {
                    Diamonds(x - 11, targetY, -.4, -1.3, color);
                    Diamonds(x + 11, targetY, .4, -1.3, color);
                }
                else if (lane == 0)
                {
                    Diamonds(x, targetY, -5, -.4, color); Diamonds(x + 22, targetY, -5, .4, color);
                }
                else if (lane == 1)
                {
                    Diamonds(x, targetY, -5, -.4, color); Diamonds(x, targetY, 5, -.4, color);
                }
                else
                {
                    Diamonds(x, targetY, 5, -.4, color); Diamonds(x - 22, targetY, 5, .4, color);
                }
            }
        }
        readonly List<GmlObject> indicators = new List<GmlObject>();
        void Diamonds(double x, double y, double vx, double vy, double color)
        {
            for (int i = 0; i < 4; i++)
                hitDiamonds.particles.Add(new Particle { x = x, y = y, vx = random.NextDouble() * .5 * vx,
                    vy = random.NextDouble() * .5 * vy, sx = 1, sy = 1, alpha = .8, frame = random.Next(4), color = color });
        }
        void UpdateParticles(double elapsed)
        {
            Advance(hitSquares, elapsed, 4.8, 240, 9.6);
            Advance(hitDiamonds, elapsed, 3.2, 240, 0);
            Advance(backgroundFast, elapsed, .5, 60, 0);
            Advance(backgroundSlow, elapsed, .25, 60, 0);
            foreach (var group in new[] { backgroundFast, backgroundSlow })
                foreach (var p in group.particles)
                {
                    p.x += Mod("particlexpower") * elapsed * 60;
                    p.y += Mod("particleypower") * elapsed * 60;
                }
            if (!UsesRoomBackgroundParticles) particleTimer += elapsed * 60;
            while (!UsesRoomBackgroundParticles && particleTimer >= 2)
            {
                particleTimer -= 2;
                double density = Number(Member(global, "op_bgparticles"));
                if (density <= 0) continue;
                double x = random.Next(321), y = random.Next(181);
                for (int i = 0; i < 1 / density + 1; i++)
                    backgroundFast.particles.Add(new Particle { x = x, y = y,
                        vx = (random.NextDouble() * 2 - 1) * 1.5, vy = (random.NextDouble() * 2 - 1) * 1.5,
                        sx = 1, sy = 1, alpha = 1, frame = random.Next(4), color = 16777215 });
            }
            foreach (var rect in indicators) rect["age"] = Number(rect["age"]) + elapsed;
            indicators.RemoveAll(r => Number(r["age"]) >= .5);
        }
        static void Advance(ParticleGroup group, double elapsed, double fade, double speed, double shrink)
        {
            foreach (var p in group.particles)
            {
                p.alpha -= elapsed * fade; p.sx -= elapsed * shrink; p.sy -= elapsed * shrink;
                p.x += p.vx * elapsed * speed; p.y += p.vy * elapsed * speed;
            }
            group.particles.RemoveAll(p => p.alpha <= 0 || p.sx <= 0 || p.sy <= 0 || p.x < -100 || p.x > 420 || p.y < -100 || p.y > 280);
        }
        void BurstBackground(bool right, double count)
        {
            for (int i = 0; i < Math.Ceiling(count) * 2; i++)
                backgroundSlow.particles.Add(new Particle { x = right ? 190 : 130, y = random.Next(-50, 231),
                    vx = random.NextDouble() * .5 * (right ? 1 : -1) * 1.5 * (3 + random.NextDouble() * 2) * Mod("pburstspeed", 1),
                    sx = 1, sy = 1, alpha = 1, frame = random.Next(4), color = 16777215 });
        }
        void EmitParticles(ParticleGroup group)
        {
            drawingDepth = group.depth;
            foreach (var p in group.particles)
            {
                if(group.kind==5)
                {
                    double age=p.alpha;
                    double gravity=600*(age-Math.Sin(age*Math.PI/3)*3/Math.PI);
                    double radius=((p.vr*.5-p.vr*Math.Pow(2,-10*age-1))*1.4426950408889634+age)*12;
                    double angle=p.rotation*Math.PI/180;
                    Sprite(group.texture,p.frame,p.x+Math.Cos(angle)*radius,p.y+Math.Sin(angle)*radius+gravity,
                        p.sx,p.sy,0,PackedColor(p.color));
                    continue;
                }
                var color = PackedColor(p.color); color.a = (float)Math.Max(0, Math.Min(1, p.alpha));
                Sprite(group.texture, p.frame, p.x, p.y, p.sx, p.sy, p.rotation, color);
            }
        }
        void DrawParticles()
        {
            drawShader = null; drawMatrix = Matrix4x4.identity; surfaceTarget = null;
            blendSource = 5; blendDestination = 10; blendOperation = 0;
            uniforms.Clear(); samplers.Clear();
            foreach (var group in new[] { backgroundFast, backgroundSlow, hitSquares, hitDiamonds }) {
                if (UsesRoomBackgroundParticles &&
                    (group == backgroundFast || group == backgroundSlow)) continue;
                drawingOwner = group == hitSquares || group == hitDiamonds ? "lane-hit-particles" : "background-particles";
                EmitParticles(group);
            }
            drawingDepth = -375;
            drawingOwner = "lane-hit-particles";
            foreach (var rect in indicators)
            {
                double age = Number(rect["age"]);
                double dx = EaseByName("EaseOutExpo", age, 0, rect.type == "wide-indicator" ? 27 : 15, 1d / 3);
                double dy = EaseByName("EaseOutExpo", age, 0, 7, 1d / 3);
                double x = Number(rect["x"]), y = Number(rect["y"]);
                var color = PackedColor(Number(rect["color"]));
                color.a = age < 1d / 6 ? 1 : (float)EaseByName("EaseOutExpo", age - 1d / 6, 1, -1, 1d / 3);
                Rectangle(Math.Round(x - dx), Math.Round(y - dy),
                    Math.Round(x + dx + (rect.type == "wide-indicator" ? 1 : 0)), Math.Round(y + dy) + 1, true, color);
            }
        }
    }
}
