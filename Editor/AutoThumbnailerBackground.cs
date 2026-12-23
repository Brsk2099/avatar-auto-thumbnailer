using UnityEngine;

namespace AvatarAutoThumbnailer.EditorTools
{
    static class AutoThumbnailerBackground
    {
        enum Pattern
        {
            None,
            Vertical,
            Stars,
            Dots,
            Stripes,
            Bokeh,
        }

        struct Style
        {
            public Color Center;
            public Color Edge;
            public Pattern Pattern;
            public float PatternAlpha;

            public Style(int center, int edge, Pattern pattern = Pattern.None, float patternAlpha = 0)
            {
                Center = FromHex(center);
                Edge = FromHex(edge);
                Pattern = pattern;
                PatternAlpha = patternAlpha;
            }
        }

        static Color FromHex(int rgb)
        {
            return new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f);
        }

        static Style GetStyle(AutoThumbnailer settings)
        {
            switch (settings.background)
            {
                case BackgroundPreset.White: return new Style(0xffffff, 0xe6e8ec);
                case BackgroundPreset.Pink: return new Style(0xfff6f9, 0xf0bfd0);
                case BackgroundPreset.Mint: return new Style(0xf4fcf8, 0xa9dccb);
                case BackgroundPreset.Lavender: return new Style(0xf8f5ff, 0xc3b4ec);
                case BackgroundPreset.Sunset: return new Style(0xffd9a8, 0xc77fb0, Pattern.Vertical);
                case BackgroundPreset.Night: return new Style(0x4a5f96, 0x141a33, Pattern.Stars, 0.9f);
                case BackgroundPreset.Dots: return new Style(0xeaf4ff, 0xb5d3f2, Pattern.Dots, 0.65f);
                case BackgroundPreset.Stripe: return new Style(0xfff3f7, 0xf6cedb, Pattern.Stripes, 0.5f);
                case BackgroundPreset.Bokeh: return new Style(0xfff1da, 0xe9bd8f, Pattern.Bokeh, 0.32f);
                case BackgroundPreset.CustomColor: return new Style { Center = settings.centerColor, Edge = settings.edgeColor };
                default: return new Style(0xf4f7fc, 0xb9c8df);
            }
        }

        /// <summary>背景を描く。配列は上の行から順番</summary>
        public static Color[] Draw(AutoThumbnailer settings, int width, int height)
        {
            if (settings.background == BackgroundPreset.Image && settings.backgroundImage)
            {
                return DrawImage(settings.backgroundImage, width, height);
            }

            var style = GetStyle(settings);
            var pixels = new Color[width * height];

            // 顔のあたりが一番明るくなるように、中心を少し上に置く
            var centerX = width * 0.5f;
            var centerY = height * 0.38f;
            var radius = Distance(centerX, height - centerY) * 0.85f;
            var scale = width / 1200f;

            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var px = x + 0.5f;
                    var py = y + 0.5f;

                    var t = style.Pattern == Pattern.Vertical
                        ? 1 - py / height
                        : Distance(px - centerX, py - centerY) / radius;
                    var color = Color.Lerp(style.Center, style.Edge, t);

                    var amount = GetPattern(style.Pattern, px / scale, py / scale);
                    if (amount > 0)
                    {
                        color = Color.Lerp(color, Color.white, Mathf.Min(1, amount) * style.PatternAlpha);
                    }

                    pixels[y * width + x] = color;
                }
            }

            return pixels;
        }

        static float GetPattern(Pattern pattern, float x, float y)
        {
            switch (pattern)
            {
                case Pattern.Stars: return Stars(x, y);
                case Pattern.Dots: return Dots(x, y);
                case Pattern.Stripes: return Stripes(x, y);
                case Pattern.Bokeh: return Bokeh(x, y);
                default: return 0;
            }
        }

        // 70pxのマスごとに星を1つ、少しずらして置く
        static float Stars(float x, float y)
        {
            const float cell = 70;

            var cellX = Mathf.FloorToInt(x / cell);
            var cellY = Mathf.FloorToInt(y / cell);
            float result = 0;

            for (var j = cellY - 1; j <= cellY + 1; j++)
            {
                for (var i = cellX - 1; i <= cellX + 1; i++)
                {
                    if (Random(i, j) < 0.35f) continue;

                    var starX = (i + Random(i, j + 57)) * cell;
                    var starY = (j + Random(i + 13, j + 7)) * cell;
                    var size = 1.2f + 3f * Mathf.Pow(Random(i + 91, j), 4);
                    var distance = Distance(x - starX, y - starY);

                    var star = Mathf.Clamp01(size - distance + 0.5f) * (0.4f + 0.6f * Random(i + 5, j + 3));
                    if (size > 2.2f)
                    {
                        star += 0.25f * Mathf.Clamp01(1 - distance / (size * 4));
                    }

                    result = Mathf.Max(result, star);
                }
            }

            return result;
        }

        static float Dots(float x, float y)
        {
            const float spacingX = 86.6f;
            const float spacingY = 75;
            const float radius = 15;

            var row = Mathf.FloorToInt(y / spacingY);
            var shift = (row & 1) * spacingX / 2;
            var dx = Mathf.Repeat(x + shift, spacingX) - spacingX / 2;
            var dy = Mathf.Repeat(y, spacingY) - spacingY / 2;

            return Mathf.Clamp01(radius - Distance(dx, dy) + 0.5f);
        }

        static float Stripes(float x, float y)
        {
            const float spacing = 90;

            var position = Mathf.Repeat((x + y) * 0.7071f, spacing);
            return Mathf.Clamp01(Mathf.Min(position, spacing / 2 - position) + 0.5f);
        }

        static float Bokeh(float x, float y)
        {
            float result = 0;
            for (var i = 0; i < 22; i++)
            {
                var radius = 40 + 95 * Random(i, 3);
                var distance = Distance(x - Random(i, 1) * 1200, y - Random(i, 2) * 900);

                var circle = Mathf.Clamp01((radius - distance) / 4);
                var brightness = 0.35f + 0.65f * Random(i, 4);
                var rim = 0.7f + 0.3f * Mathf.Clamp01(distance / radius);
                result += circle * brightness * rim;
            }

            return result;
        }

        static float Distance(float x, float y)
        {
            return Mathf.Sqrt(x * x + y * y);
        }

        // 毎回同じ模様になるように、位置から決まる乱数を使う
        static float Random(int a, int b)
        {
            unchecked
            {
                var h = (uint)(a * 374761393 + b * 668265263 + 1274126177);
                h = (h ^ h >> 13) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xffffff) / 16777216f;
            }
        }

        static Color[] DrawImage(Texture2D source, int width, int height)
        {
            var readable = CopyReadable(source);

            // 縦横比が違うときは真ん中を切り出す
            var sourceAspect = (float)source.width / source.height;
            var aspect = (float)width / height;
            var scaleX = sourceAspect > aspect ? aspect / sourceAspect : 1;
            var scaleY = sourceAspect > aspect ? 1 : sourceAspect / aspect;

            var pixels = new Color[width * height];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var u = 0.5f + ((x + 0.5f) / width - 0.5f) * scaleX;
                    var v = 0.5f - ((y + 0.5f) / height - 0.5f) * scaleY;
                    pixels[y * width + x] = readable.GetPixelBilinear(u, v);
                }
            }

            Object.DestroyImmediate(readable);
            return pixels;
        }

        // Read/Writeがオフのテクスチャは直接読めないのでコピーする
        static Texture2D CopyReadable(Texture2D source)
        {
            var target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;

            Graphics.Blit(source, target);
            RenderTexture.active = target;

            var copy = new Texture2D(source.width, source.height, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp };
            copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            copy.Apply();

            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            return copy;
        }
    }
}
