// ScorebugPoly.cs - a block that is not a rectangle.
//
// UI Toolkit draws rectangles with rounded corners and nothing else, so the styles with slanted
// ends, cut corners or a point draw their own blocks here. It is an ordinary element in every other
// way: it has a place and a size, and labels and logos go inside it as children. Only the fill is
// drawn by hand, in place of a background colour.
//
// The edges are feathered over about a pixel. UI Toolkit smooths a rounded rectangle itself but
// draws a mesh exactly as given, and a slanted edge without this is a staircase.
//
// Convex shapes only, given clockwise from any corner. That is all the styles need, and it is what
// makes growing and shrinking the outline (for the feather, the border and the ring) a matter of
// moving each corner along its own diagonal.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace CustomScoreboard.UI
{
    internal sealed class ScorebugPoly : VisualElement
    {
        /// <summary>How wide the soft edge is, in scorebug pixels, half of it either side of the line.</summary>
        private const float Feather = 0.8f;

        private readonly List<Vector2> _outline = new List<Vector2>();
        private float _ring;

        private Color _fill;
        private Color _border;
        private float _borderWidth;
        // What is left of the fill at either end, for the ones that fade away.
        private float _fadeLeft = 1f, _fadeRight = 1f;
        private ScorebugGradient _gradient;
        private Rect _gradientArea;
        private Vector2 _corner;
        private Texture2D _picture;
        private Color _pictureTint;
        private Vector2 _pictureSize;

        /// <summary>What it is filled with, for reading text against - see ScorebugTextOutline.</summary>
        public Color Fill { get { return _fill; } }

        /// <summary>The fade drawn in place of that, if there is one.</summary>
        public ScorebugGradient Gradient { get { return _gradient; } }

        /// <param name="outline">The corners, clockwise, in the parent's coordinates.</param>
        public ScorebugPoly(List<Vector2> outline, Color fill)
        {
            _fill = fill;
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            SetOutline(outline, 0f);
            generateVisualContent += Draw;
        }

        /// <summary>A line of a given width round the outside of a shape, and nothing inside it.</summary>
        public static ScorebugPoly Ring(List<Vector2> outline, float width, Color color)
        {
            var ring = new ScorebugPoly(outline, color);
            ring._ring = width;
            ring.SetOutline(outline, width);
            return ring;
        }

        /// <summary>
        /// Takes the corners and gives the element the box round them, so that anything asking
        /// where it is - layout, clipping, a filter over the whole bug - gets the right answer.
        /// </summary>
        private void SetOutline(List<Vector2> outline, float grow)
        {
            float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
            foreach (Vector2 p in outline)
            {
                left = Mathf.Min(left, p.x);
                top = Mathf.Min(top, p.y);
                right = Mathf.Max(right, p.x);
                bottom = Mathf.Max(bottom, p.y);
            }

            _outline.Clear();
            _corner = new Vector2(left - grow, top - grow);
            foreach (Vector2 p in outline) _outline.Add(p - _corner);

            style.left = _corner.x;
            style.top = _corner.y;
            style.width = right - left + grow * 2f;
            style.height = bottom - top + grow * 2f;
        }

        public void SetFill(Color fill)
        {
            _fill = fill;
            _gradient = null;
            MarkDirtyRepaint();
        }

        /// <summary>
        /// Fills it with a fade instead of one colour. The fill it had still says how solid.
        /// </summary>
        /// <param name="area">
        /// What the fade runs across, in the same coordinates as the corners. Two shapes given the
        /// same area carry one fade between them.
        /// </param>
        public void SetGradient(ScorebugGradient gradient, Rect area)
        {
            _gradient = gradient;
            _gradientArea = area;
            MarkDirtyRepaint();
        }

        /// <summary>How much of the fill is left at each end: 0 is gone, 1 is all of it.</summary>
        public void SetFade(float left, float right)
        {
            _fadeLeft = left;
            _fadeRight = right;
            MarkDirtyRepaint();
        }

        /// <summary>A border inside the edge, the way a box has one.</summary>
        public void SetBorder(float width, Color color)
        {
            _borderWidth = Mathf.Max(0f, width);
            _border = color;
            MarkDirtyRepaint();
        }

        /// <summary>
        /// A picture over the middle of the fill, cut to the same shape and never stretched. An
        /// image inside an element can only be cut to a box, so a crest bigger than the shape
        /// would fill in the corners the shape leaves out.
        /// </summary>
        public void SetPicture(Texture2D picture, Vector2 room, Color tint)
        {
            _picture = picture;
            _pictureTint = tint;
            if (picture != null)
            {
                float fit = Mathf.Min(room.x / picture.width, room.y / picture.height);
                _pictureSize = new Vector2(picture.width * fit, picture.height * fit);
            }
            MarkDirtyRepaint();
        }

        /// <summary>
        /// Repaints the fill and the border, for SCOREBOARD OPACITY. A gradient keeps its own
        /// colours and takes only the new opacity.
        /// </summary>
        public void Repaint(Color fill, Color border)
        {
            _fill = fill;
            _border = border;
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            if (_outline.Count < 3) return;
            const float half = Feather / 2f;

            if (_ring > 0f)
            {
                Band(context, new[] { -half, half, _ring - half, _ring + half }, _fill);
                return;
            }

            // The middle, and a skirt round it running out to nothing.
            List<Vector2> inner = Grown(-half);
            List<Vector2> outer = Grown(half);
            if (_gradient != null)
            {
                var area = new Rect(_gradientArea.position - _corner, _gradientArea.size);
                _gradient.Fill(context, inner, area, _fill.a);
                _gradient.Skirt(context, inner, outer, area, _fill.a);
            }
            else
            {
                int n = _outline.Count;
                var mesh = context.Allocate(n * 2, (n - 2) * 3 + n * 6);
                for (int i = 0; i < n; i++) Put(mesh, inner[i], FillAt(inner[i].x, 1f));
                for (int i = 0; i < n; i++) Put(mesh, outer[i], FillAt(outer[i].x, 0f));
                for (int i = 1; i < n - 1; i++) Triangle(mesh, 0, i, i + 1);
                for (int i = 0; i < n; i++) Quad(mesh, n + i, n + (i + 1) % n, (i + 1) % n, i);
            }

            if (_picture != null) DrawPicture(context, inner);

            if (_borderWidth > 0f && _border.a > 0f)
                Band(context, new[] { -_borderWidth - half, -_borderWidth + half, -half, half }, _border);
        }

        private void DrawPicture(MeshGenerationContext context, List<Vector2> shape)
        {
            if (_pictureSize.x <= 0f || _pictureSize.y <= 0f) return;
            var from = new Vector2(resolvedStyle.width, resolvedStyle.height) / 2f - _pictureSize / 2f;
            Vector2 to = from + _pictureSize;

            // The part of the shape the picture reaches.
            List<Vector2> part = Cut(shape, p => p.x - from.x);
            part = Cut(part, p => to.x - p.x);
            part = Cut(part, p => p.y - from.y);
            part = Cut(part, p => to.y - p.y);
            int n = part.Count;
            if (n < 3) return;

            var mesh = context.Allocate(n, (n - 2) * 3, _picture);
            Rect uv = mesh.uvRegion;
            foreach (Vector2 p in part)
            {
                float u = (p.x - from.x) / _pictureSize.x, v = 1f - (p.y - from.y) / _pictureSize.y;
                mesh.SetNextVertex(new Vertex
                {
                    position = new Vector3(p.x, p.y, Vertex.nearZ),
                    tint = _pictureTint,
                    uv = new Vector2(uv.x + u * uv.width, uv.y + v * uv.height)
                });
            }
            for (int i = 1; i < n - 1; i++) Triangle(mesh, 0, i, i + 1);
        }

        /// <summary>What is left of a convex shape on the side of a line where this is positive.</summary>
        internal static List<Vector2> Cut(List<Vector2> shape, System.Func<Vector2, float> side)
        {
            var kept = new List<Vector2>(shape.Count + 1);
            for (int i = 0; i < shape.Count; i++)
            {
                Vector2 a = shape[i], b = shape[(i + 1) % shape.Count];
                float sa = side(a), sb = side(b);
                if (sa >= 0f) kept.Add(a);
                if (sa >= 0f != sb >= 0f) kept.Add(Vector2.Lerp(a, b, sa / (sa - sb)));
            }
            return kept;
        }

        /// <summary>
        /// A line following the outline: clear at the first of four distances from it, solid
        /// between the second and third, clear again at the fourth.
        /// </summary>
        private void Band(MeshGenerationContext context, float[] at, Color color)
        {
            int n = _outline.Count;
            var mesh = context.Allocate(n * 4, n * 18);
            for (int row = 0; row < 4; row++)
            {
                Color shade = color;
                if (row == 0 || row == 3) shade.a = 0f;
                foreach (Vector2 p in Grown(at[row])) Put(mesh, p, shade);
            }

            for (int row = 0; row < 3; row++)
                for (int i = 0; i < n; i++)
                {
                    int next = (i + 1) % n;
                    Quad(mesh, (row + 1) * n + i, (row + 1) * n + next, row * n + next, row * n + i);
                }
        }

        private Color FillAt(float x, float solid)
        {
            float width = resolvedStyle.width;
            float t = width > 0f ? Mathf.Clamp01(x / width) : 0f;
            Color c = _fill;
            c.a *= Mathf.Lerp(_fadeLeft, _fadeRight, t) * solid;
            return c;
        }

        /// <summary>The outline moved outwards, or inwards for a negative distance.</summary>
        private List<Vector2> Grown(float by)
        {
            int n = _outline.Count;
            var moved = new List<Vector2>(n);
            for (int i = 0; i < n; i++)
            {
                Vector2 a = Outwards(_outline[(i + n - 1) % n], _outline[i]);
                Vector2 b = Outwards(_outline[i], _outline[(i + 1) % n]);
                // The point that is `by` away from both of the edges that meet here.
                moved.Add(_outline[i] + (a + b) / (1f + Vector2.Dot(a, b)) * by);
            }
            return moved;
        }

        /// <summary>Straight out from an edge, for corners listed clockwise with y going down.</summary>
        private static Vector2 Outwards(Vector2 from, Vector2 to)
        {
            Vector2 along = (to - from).normalized;
            return new Vector2(along.y, -along.x);
        }

        internal static void Put(MeshWriteData mesh, Vector2 at, Color color)
        {
            mesh.SetNextVertex(new Vertex { position = new Vector3(at.x, at.y, Vertex.nearZ), tint = color });
        }

        internal static void Triangle(MeshWriteData mesh, int a, int b, int c)
        {
            mesh.SetNextIndex((ushort)a);
            mesh.SetNextIndex((ushort)b);
            mesh.SetNextIndex((ushort)c);
        }

        internal static void Quad(MeshWriteData mesh, int a, int b, int c, int d)
        {
            Triangle(mesh, a, b, c);
            Triangle(mesh, a, c, d);
        }
    }
}
