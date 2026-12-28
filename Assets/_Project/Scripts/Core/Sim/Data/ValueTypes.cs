using System;

namespace Underlord.Core
{
    /// <summary>
    /// Engine-free 2D vector used by CityData.mapPosition.
    /// The engine asset wrapper converts to/from the engine Vector2.
    /// </summary>
    [Serializable]
    public struct Vec2
    {
        public float x;
        public float y;

        public Vec2(float x, float y)
        {
            this.x = x;
            this.y = y;
        }
    }

    /// <summary>
    /// Engine-free RGBA colour (0..1 per channel) used by IngredientData.liquidColor and FactionData.color.
    /// The engine asset wrappers convert to/from the engine Color.
    /// </summary>
    [Serializable]
    public struct ColorRGBA
    {
        public float r;
        public float g;
        public float b;
        public float a;

        public ColorRGBA(float r, float g, float b, float a)
        {
            this.r = r;
            this.g = g;
            this.b = b;
            this.a = a;
        }
    }
}
