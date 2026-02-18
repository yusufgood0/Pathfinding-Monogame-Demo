using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Pathfinding_with_Monogame
{
    internal class Fuel
    {
        Vector2 _pos;
        Vector2 _velocity; // Unimplemented, but could be used to make fuel move around
        float _time;
        public Fuel(Vector2 pos, float time, Vector2 speed)
        {
            _pos = pos;
            _time = time;
            _velocity = speed;
        }
        public void Update(float dt)
        {
            _time -= dt;
        }
        public void Refuel(float r)
        {
            _time = r;
        }
        /// <summary>
        /// Just a bit more optimized since it avoids sqrt
        /// </summary>
        /// <param name="i"></param>
        /// <param name="allowedError"></param>
        /// <returns></returns>
        public bool IsClose(Vector2 i, float allowedError) 
        {
            return Vector2.DistanceSquared(i, this.Position) < allowedError * allowedError;
        }
        public void SetPosition(Vector2 pos)
        {
            _pos = pos;
        }
        public bool IsSame(Fuel i, float allowedError)
            => IsClose(i.Position, allowedError);
        public Vector2 Position => _pos;
        public float TimeLeft => _time;
    }
}
