using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

namespace Pathfinding_with_Monogame
{
    internal class Bot
    {
        Vector2 _pos;
        Vector2 _vel;
        float _yaw;
        float _pitch;
        public Bot(Vector2 pos, Vector2 vel, float yaw)
        {
            _pos = pos;
            _vel = vel;
            _yaw = yaw;
        }
    }
}
