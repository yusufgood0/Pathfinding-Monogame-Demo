using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Pathfinding_with_Monogame
{
    public class Game1 : Game
    {
        GraphicsDeviceManager graphics;
        SpriteBatch spriteBatch;

        Texture2D pixel;

        // ---------- Robot ----------
        Vector2 robotPos = new Vector2(400, 300);
        Vector2 robotVel = Vector2.Zero;
        float robotHeading = 0f;
        Rectangle robotBounds => new Rectangle((int)robotPos.X, (int)robotPos.Y, 20, 20);

        float maxSpeed = 200f;           // px/sec
        float maxSwivel = 0.5f;           // rotate/sec
        float acceleration = 10f;           // px/sec
        float friction = 0.92f;           // percent
        float intakeTime = 0.4f;

        // ---------- Vision ----------
        float fovAngle = MathHelper.ToRadians(70);
        float fovDistance = 250f;

        // ---------- Game Pieces ----------
        List<Fuel> pieces = new();
        List<Vector2> visiblePieces = new();
        List<Fuel> cachedPieces = new();

        // ---------- Planned Route ----------
        List<Vector2> route = new();

        // ---------- Constants ----------
        const float MEMORY_TIME = 1.0f; // seconds
        const int FUEL_COUNT = 400;
        const int INTAKE_SIZE = 40;

        Random rng = new();

        public Game1()
        {
            graphics = new GraphicsDeviceManager(this);
            Content.RootDirectory = "Content";
            IsMouseVisible = true;
        }

        protected override void Initialize()
        {
            // Generate random pieces
            for (int i = 0; i < FUEL_COUNT; i++)
            {
                pieces.Add(new Fuel(
                    new Vector2(
                        (float)(rng.NextDouble() * graphics.PreferredBackBufferWidth),
                        (float)(rng.NextDouble() * graphics.PreferredBackBufferHeight)),
                    1,
                    Vector2.Zero));
            }

            base.Initialize();
        }

        protected override void LoadContent()
        {
            spriteBatch = new SpriteBatch(GraphicsDevice);
            pixel = new Texture2D(GraphicsDevice, 1, 1);
            pixel.SetData(new[] { Color.White });
        }

        protected override void Update(GameTime gameTime)
        {
            float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;

            HandleInput(dt);

            DetectVisiblePieces();
            cachedPieces.RemoveAll(p => p.TimeLeft <= 0 || p.IsSame(robotPos, INTAKE_SIZE));
            PlanRoute();

            // Simple physics and robot movement 
            robotPos += robotVel * dt;
            robotVel *= friction; // simple friction
            for (int i = 0; i < pieces.Count; i++)
            {
                if (Vector2.DistanceSquared(robotPos, pieces[i].Position) < INTAKE_SIZE * INTAKE_SIZE)
                {
                    // Collect the piece and spawn a new one elsewhere
                    pieces.RemoveAt(i);
                    pieces.Add(new Fuel(
                        new Vector2(
                        (float)(rng.NextDouble() * graphics.PreferredBackBufferWidth),
                        (float)(rng.NextDouble() * graphics.PreferredBackBufferHeight)), 1, Vector2.Zero));
                    i--;
                }
            }
            for (int i = 0; i < cachedPieces.Count; i++)
            {
                cachedPieces[i].Update((float)gameTime.ElapsedGameTime.TotalSeconds);
            }
            base.Update(gameTime);
        }

        void HandleInput(float dt)
        {
            var k = Keyboard.GetState();

            if (k.IsKeyDown(Keys.A)) robotHeading -= 2f * dt;
            if (k.IsKeyDown(Keys.D)) robotHeading += 2f * dt;

            Vector2 forward = new Vector2(
                (float)Math.Cos(robotHeading),
                (float)Math.Sin(robotHeading));

            if (k.IsKeyDown(Keys.W)) robotPos += forward * maxSpeed * dt;
            if (k.IsKeyDown(Keys.S)) robotPos -= forward * maxSpeed * dt;

            if (route.Count > 0 && k.IsKeyDown(Keys.Space))
            {
                robotVel += Vector2.Normalize(route[0] - robotPos) * acceleration;


                // TurnTowards next route point
                //if (cachedPieces.Count > 0 && visiblePieces.Count < 15 && route.Count > 0)
                //{
                //    var ordered = cachedPieces.OrderBy(p => Vector2.DistanceSquared(p.Position, robotPos));
                //    Vector2 dif = route[0] - robotPos;
                //    float vectorAngle = MathF.Atan2(dif.Y, dif.X);
                //    float ds = vectorAngle - robotHeading;

                //    robotHeading += Math.Clamp(dt * ds, -maxSwivel, maxSwivel); // can confuse and wrap counter-clockwise do to angle wrapping. Needs fixing
                //    robotHeading = (float)(robotHeading % (Math.PI * 2));
                //}
                //else
                //if (cachedPieces.Count == 0 && visiblePieces.Count == 0)
                //{
                //    // No pieces anywhere, just spin in place
                //    robotHeading += maxSwivel * dt * 5;
                //    robotHeading = (float)(robotHeading % (Math.PI * 2));
                //}
            }

        }

        // Vision
        void DetectVisiblePieces()
        {
            visiblePieces.Clear();

            Vector2 forward = new Vector2(
                (float)Math.Cos(robotHeading),
                (float)Math.Sin(robotHeading));

            foreach (var p in pieces)
            {
                Vector2 toPiece = p.Position - robotPos;
                float dist = toPiece.Length();

                if (dist > fovDistance)
                    continue;

                toPiece.Normalize();
                float angle = (float)Math.Acos(Vector2.Dot(forward, toPiece));

                if (angle < fovAngle / 2f)
                    visiblePieces.Add(p.Position);
            }
            // Update cached pieces based on visibility, add new ones, and remove ones we see again to reset their timers
            foreach (Vector2 piece in visiblePieces)
            {
                for (int i = 0; i < cachedPieces.Count; i++)
                {
                    if (cachedPieces[i].IsSame(piece, 10))
                    {
                        cachedPieces.RemoveAt(i);
                        break;
                    }
                }
                cachedPieces.Add(new Fuel(piece, MEMORY_TIME, Vector2.Zero));
            }
        }

        // Route Planning
        // maximize pieces/time
        void PlanRoute()
        {
            route.Clear();

            var remaining = new List<Vector2>(cachedPieces.ConvertAll(i => i.Position));
            Vector2 current = robotPos;
            float totalTime = 0;

            while (remaining.Count > 0)
            {
                float maxAngularSpeed = 4.5f; // rad/sec (tune)
                float clusterRadius = 25f;

                Vector2 best = Vector2.Zero;
                Vector2 bestHeading = AngleVec(robotHeading);
                float bestScore = float.MinValue;

                foreach (var candidate in remaining)
                {
                    Vector2 toTarget = candidate - current;
                    float dist = toTarget.Length();
                    Vector2 dir = toTarget / dist;

                    // Turn Cost
                    float dot = MathHelper.Clamp(Vector2.Dot(bestHeading, dir), -1f, 1f);
                    float angle = (float)Math.Acos(dot);
                    float turnTime = angle / maxAngularSpeed;

                    // Travel Time
                    float travelTime = dist / maxSpeed;

                    // Cluster Bonus
                    int clusterCount = 0;
                    foreach (var other in remaining)
                    {
                        if (Vector2.Distance(candidate, other) < clusterRadius)
                            clusterCount++;
                    }

                    // Total Time
                    float time = travelTime + turnTime + intakeTime;

                    // Score
                    float piecesValue = clusterCount;   // number of balls we expect to get
                    float score = piecesValue / time;

                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = candidate;
                        bestHeading = dir;
                    }
                }

                // Apply selection
                route.Add(best);

                float moveDist = Vector2.Distance(current, best);
                float moveTime = moveDist / maxSpeed;
                totalTime += moveTime + intakeTime;

                current = best;
                remaining.Remove(best);

                if (totalTime > 3.0f)
                    break;
            }
        }

        // Drawing 
        protected override void Draw(GameTime gameTime)
        {
            GraphicsDevice.Clear(Color.Black);

            spriteBatch.Begin();

            DrawPieces(pieces.ConvertAll(i => i.Position), Color.Gray);
            DrawPieces(cachedPieces.ConvertAll(i => i.Position), Color.DarkCyan);
            DrawPieces(visiblePieces, Color.Lime);

            DrawRobot();
            DrawRoute();

            spriteBatch.End();

            base.Draw(gameTime);
        }
        void DrawPieces(List<Vector2> list, Color c)
        {
            foreach (var p in list)
                spriteBatch.Draw(pixel,
                    new Rectangle((int)p.X - 4, (int)p.Y - 4, 8, 8),
                    c);
        }
        void DrawRobot()
        {
            spriteBatch.Draw(pixel,
                robotBounds,
                new Rectangle(0, 0, 1, 1),
                Color.Cyan, robotHeading, new Vector2(0.5f, 0.5f), 0, 0);

            // Heading line
            Vector2 end = robotPos + new Vector2(
                (float)Math.Cos(robotHeading),
                (float)Math.Sin(robotHeading)) * 30;

            DrawLine(robotPos, end, Color.White);

            // FOV edges
            DrawLine(robotPos, robotPos + AngleVec(robotHeading - fovAngle / 2) * fovDistance, Color.DarkOrange);
            DrawLine(robotPos, robotPos + AngleVec(robotHeading + fovAngle / 2) * fovDistance, Color.DarkOrange);
        }
        void DrawRoute()
        {
            Vector2 prev = robotPos;
            for (int i = 0; i < route.Count; i++)
            {
                var p = route[i];
                Color c = Color.Lerp(Color.Red, Color.Blue, (float)i / (float)route.Count);
                DrawLine(prev, p, c);
                prev = p;
            }
        }
        void DrawLine(Vector2 a, Vector2 b, Color c)
        {
            Vector2 d = b - a;
            float len = d.Length();
            float rot = (float)Math.Atan2(d.Y, d.X);

            spriteBatch.Draw(pixel,
                a,
                null,
                c,
                rot,
                Vector2.Zero,
                new Vector2(len, 2),
                SpriteEffects.None,
                0);
        }
        // Utility/Helper
        Vector2 AngleVec(float angle)
            => new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle));
    }

}
