using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace LonesomeCipher.Kickstart2D.Editor
{
    /// <summary>
    /// Supported vector icon types matching Kickstart2D's Sage &amp; Carbon design language.
    /// </summary>
    public enum IconType
    {
        Overview,
        LevelSpawners,
        KinematicsLab,
        Doctor2D,
        SpriteAnimLab,
        SpawnPlayer,
        SolidPlatform,
        OneWayLedge,
        StaticHazard,
        Refresh,
        CheckpointBeacon,
        PatrolSentinel,
        HowToUse
    }

    /// <summary>
    /// Reusable UI Toolkit VisualElement that renders crisp, razor-sharp vector line art
    /// via Unity 6's Painter2D (generateVisualContent).
    /// </summary>
#if UNITY_6000_0_OR_NEWER
    [UxmlElement]
    public partial class KickstartIcon : VisualElement
    {
        [UxmlAttribute("icon-type")]
        public IconType Type
        {
            get => _type;
            set
            {
                if (_type != value)
                {
                    _type = value;
                    MarkDirtyRepaint();
                }
            }
        }

        [UxmlAttribute("tint-color")]
        public Color TintColor
        {
            get => _tintColor;
            set
            {
                if (_tintColor != value)
                {
                    _tintColor = value;
                    MarkDirtyRepaint();
                }
            }
        }
#else
    public partial class KickstartIcon : VisualElement
    {
        public new class UxmlFactory : UxmlFactory<KickstartIcon, UxmlTraits> { }

        public new class UxmlTraits : VisualElement.UxmlTraits
        {
            private readonly UxmlEnumAttributeDescription<IconType> _typeAttr = new() { name = "icon-type", defaultValue = IconType.Overview };
            private readonly UxmlColorAttributeDescription _colorAttr = new() { name = "tint-color", defaultValue = Color.white };

            public override void Init(VisualElement ve, IUxmlAttributes bag, CreationContext cc)
            {
                base.Init(ve, bag, cc);
                var icon = (KickstartIcon)ve;
                icon.Type = _typeAttr.GetValueFromBag(bag, cc);
                icon.TintColor = _colorAttr.GetValueFromBag(bag, cc);
            }
        }

        public IconType Type
        {
            get => _type;
            set
            {
                if (_type != value)
                {
                    _type = value;
                    MarkDirtyRepaint();
                }
            }
        }

        public Color TintColor
        {
            get => _tintColor;
            set
            {
                if (_tintColor != value)
                {
                    _tintColor = value;
                    MarkDirtyRepaint();
                }
            }
        }
#endif

        private IconType _type = IconType.Overview;
        private Color _tintColor = Color.white;

        public KickstartIcon() : this(IconType.Overview, Color.white) { }

        public KickstartIcon(IconType type) : this(type, Color.white) { }

        public KickstartIcon(IconType type, Color tintColor)
        {
            _type = type;
            _tintColor = tintColor;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += OnGenerateVisualContent;
        }

        private void OnGenerateVisualContent(MeshGenerationContext mgc)
        {
            Rect r = contentRect;
            float size = Mathf.Min(r.width, r.height);
            if (size <= 1f) return;

            // Normalize coordinate system based on canonical 16x16 grid
            float scale = size / 16f;
            Vector2 offset = r.min + new Vector2((r.width - size) * 0.5f, (r.height - size) * 0.5f);

            Vector2 P(float x, float y) => offset + new Vector2(x * scale, y * scale);
            float S(float val) => val * scale;

            var p = mgc.painter2D;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.lineWidth = 1.6f * Mathf.Max(0.75f, scale);
            p.strokeColor = _tintColor;
            p.fillColor = _tintColor;

            switch (_type)
            {
                case IconType.Overview:
                    DrawOverview(p, P, S);
                    break;
                case IconType.LevelSpawners:
                    DrawLevelSpawners(p, P, S);
                    break;
                case IconType.KinematicsLab:
                    DrawKinematicsLab(p, P, S);
                    break;
                case IconType.Doctor2D:
                    DrawDoctor2D(p, P, S);
                    break;
                case IconType.SpriteAnimLab:
                    DrawSpriteAnimLab(p, P, S);
                    break;
                case IconType.SpawnPlayer:
                    DrawSpawnPlayer(p, P, S);
                    break;
                case IconType.SolidPlatform:
                    DrawSolidPlatform(p, P, S);
                    break;
                case IconType.OneWayLedge:
                    DrawOneWayLedge(p, P, S);
                    break;
                case IconType.StaticHazard:
                    DrawStaticHazard(p, P, S);
                    break;
                case IconType.Refresh:
                    DrawRefresh(p, P, S);
                    break;
                case IconType.CheckpointBeacon:
                    DrawCheckpointBeacon(p, P, S);
                    break;
                case IconType.PatrolSentinel:
                    DrawPatrolSentinel(p, P, S);
                    break;
                case IconType.HowToUse:
                    DrawHowToUse(p, P, S);
                    break;
            }
        }

        // =========================================================================
        // Vector Icon Drawing Routines (Crisp 1.6f Line Art)
        // =========================================================================

        private void DrawOverview(Painter2D p, Func<float, float, Vector2> P, Func<float, float> S)
        {
            Vector2 center = P(8.0f, 9.2f);
            float radius = S(5.6f);

            // Gauge outer arc (from 140 deg over top to 40 deg)
            p.BeginPath();
            const int steps = 14;
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                float deg = Mathf.Lerp(140f, 400f, t);
                float rad = deg * Mathf.Deg2Rad;
                Vector2 pt = center + new Vector2(Mathf.Cos(rad) * radius, Mathf.Sin(rad) * radius);
                if (i == 0) p.MoveTo(pt);
                else p.LineTo(pt);
            }
            p.Stroke();

            // Gauge needle pointing at ~290 deg (brisk upward right)
            p.BeginPath();
            p.MoveTo(center);
            float needleRad = 300f * Mathf.Deg2Rad;
            p.LineTo(center + new Vector2(Mathf.Cos(needleRad) * (radius * 0.72f), Mathf.Sin(needleRad) * (radius * 0.72f)));
            p.Stroke();

            // Center needle pivot dot
            p.BeginPath();
            p.Arc(center, S(1.1f), Angle.Degrees(0), Angle.Degrees(360), ArcDirection.Clockwise);
            p.Fill();
        }

        private void DrawLevelSpawners(Painter2D p, Func<float, float, Vector2> P, Func<float, float> S)
        {
            // Upper left grid cube
            p.BeginPath();
            p.MoveTo(P(2.2f, 2.2f));
            p.LineTo(P(6.8f, 2.2f));
            p.LineTo(P(6.8f, 6.8f));
            p.LineTo(P(2.2f, 6.8f));
            p.ClosePath();
            p.Stroke();

            // Upper right grid cube
            p.BeginPath();
            p.MoveTo(P(9.2f, 2.2f));
            p.LineTo(P(13.8f, 2.2f));
            p.LineTo(P(13.8f, 6.8f));
            p.LineTo(P(9.2f, 6.8f));
            p.ClosePath();
            p.Stroke();

            // Lower left grid cube
            p.BeginPath();
            p.MoveTo(P(2.2f, 9.2f));
            p.LineTo(P(6.8f, 9.2f));
            p.LineTo(P(6.8f, 13.8f));
            p.LineTo(P(2.2f, 13.8f));
            p.ClosePath();
            p.Stroke();

            // Lower right action '+' spawner indicator
            p.BeginPath();
            p.MoveTo(P(11.5f, 9.2f));
            p.LineTo(P(11.5f, 13.8f));
            p.MoveTo(P(9.2f, 11.5f));
            p.LineTo(P(13.8f, 11.5f));
            p.Stroke();
        }

        private void DrawKinematicsLab(Painter2D p, Func<float, float, Vector2> P, Func<float, float> S)
        {
            // Ground reference baseline
            p.BeginPath();
            p.MoveTo(P(2.0f, 13.5f));
            p.LineTo(P(14.0f, 13.5f));
            p.Stroke();

            // Smooth parabolic jump arc from (2.5, 13.5) up to apex (7.5, 3.2) down to (13.5, 13.5)
            p.BeginPath();
            const int steps = 16;
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                float x = Mathf.Lerp(2.5f, 13.5f, t);
                // Parabola: 4 * h * t * (1 - t)
                float y = 13.5f - (4f * 10.3f * t * (1f - t));
                if (i == 0) p.MoveTo(P(x, y));
                else p.LineTo(P(x, y));
            }
            p.Stroke();

            // Apex indicator dot at the peak
            p.BeginPath();
            p.Arc(P(8.0f, 3.2f), S(1.1f), Angle.Degrees(0), Angle.Degrees(360), ArcDirection.Clockwise);
            p.Fill();
        }

        private void DrawDoctor2D(Painter2D p, Func<float, float, Vector2> P, Func<float, float> S)
        {
            // Rounded medical shield / badge perimeter
            p.BeginPath();
            p.MoveTo(P(8.0f, 2.0f));
            p.LineTo(P(13.5f, 4.2f));
            p.LineTo(P(13.5f, 9.2f));
            p.LineTo(P(8.0f, 14.0f));
            p.LineTo(P(2.5f, 9.2f));
            p.LineTo(P(2.5f, 4.2f));
            p.ClosePath();
            p.Stroke();

            // Crisp medical cross in center
            p.BeginPath();
            p.MoveTo(P(8.0f, 5.2f));
            p.LineTo(P(8.0f, 10.8f));
            p.MoveTo(P(5.2f, 8.0f));
            p.LineTo(P(10.8f, 8.0f));
            p.Stroke();
        }

        private void DrawSpriteAnimLab(Painter2D p, Func<float, float, Vector2> P, Func<float, float> S)
        {
            // Outer dashed/framed sprite bounds
            p.BeginPath();
            p.MoveTo(P(2.5f, 2.5f));
            p.LineTo(P(13.5f, 2.5f));
            p.LineTo(P(13.5f, 13.5f));
            p.LineTo(P(2.5f, 13.5f));
            p.ClosePath();
            p.Stroke();

            // Corner registration crosshairs (top-left, top-right, bottom-left, bottom-right)
            p.BeginPath();
            p.MoveTo(P(1.2f, 2.5f)); p.LineTo(P(2.5f, 2.5f));
            p.MoveTo(P(2.5f, 1.2f)); p.LineTo(P(2.5f, 2.5f));

            p.MoveTo(P(14.8f, 2.5f)); p.LineTo(P(13.5f, 2.5f));
            p.MoveTo(P(13.5f, 1.2f)); p.LineTo(P(13.5f, 2.5f));

            p.MoveTo(P(1.2f, 13.5f)); p.LineTo(P(2.5f, 13.5f));
            p.MoveTo(P(2.5f, 14.8f)); p.LineTo(P(2.5f, 13.5f));

            p.MoveTo(P(14.8f, 13.5f)); p.LineTo(P(13.5f, 13.5f));
            p.MoveTo(P(13.5f, 14.8f)); p.LineTo(P(13.5f, 13.5f));
            p.Stroke();

            // Center play/stride triangle indicator
            p.BeginPath();
            p.MoveTo(P(6.2f, 5.2f));
            p.LineTo(P(11.2f, 8.0f));
            p.LineTo(P(6.2f, 10.8f));
            p.ClosePath();
            p.Fill();
        }

        private void DrawSpawnPlayer(Painter2D p, Func<float, float, Vector2> P, Func<float, float> S)
        {
            // Character head
            p.BeginPath();
            p.Arc(P(8.0f, 4.2f), S(2.2f), Angle.Degrees(0), Angle.Degrees(360), ArcDirection.Clockwise);
            p.Stroke();

            // Torso & legs
            p.BeginPath();
            p.MoveTo(P(8.0f, 6.4f));
            p.LineTo(P(8.0f, 10.8f));
            p.LineTo(P(5.2f, 14.2f));
            p.MoveTo(P(8.0f, 10.8f));
            p.LineTo(P(10.8f, 14.2f));

            // Arms
            p.MoveTo(P(4.6f, 8.8f));
            p.LineTo(P(11.4f, 8.8f));
            p.Stroke();
        }

        private void DrawSolidPlatform(Painter2D p, Func<float, float, Vector2> P, Func<float, float> S)
        {
            // Isometric / 2.5D solid block platform
            p.BeginPath();
            p.MoveTo(P(8.0f, 2.2f));
            p.LineTo(P(14.0f, 5.2f));
            p.LineTo(P(8.0f, 8.2f));
            p.LineTo(P(2.0f, 5.2f));
            p.ClosePath();
            p.Stroke();

            // Left underlayer chevron
            p.BeginPath();
            p.MoveTo(P(2.0f, 5.2f));
            p.LineTo(P(2.0f, 11.2f));
            p.MoveTo(P(8.0f, 8.2f));
            p.LineTo(P(8.0f, 14.2f));
            p.MoveTo(P(14.0f, 5.2f));
            p.LineTo(P(14.0f, 11.2f));
            p.Stroke();

            // Middle underlayer chevron
            p.BeginPath();
            p.MoveTo(P(2.0f, 8.2f));
            p.LineTo(P(8.0f, 11.2f));
            p.LineTo(P(14.0f, 8.2f));
            p.Stroke();

            // Bottom underlayer chevron
            p.BeginPath();
            p.MoveTo(P(2.0f, 11.2f));
            p.LineTo(P(8.0f, 14.2f));
            p.LineTo(P(14.0f, 11.2f));
            p.Stroke();
        }

        private void DrawOneWayLedge(Painter2D p, Func<float, float, Vector2> P, Func<float, float> S)
        {
            // Horizontal platform base tray
            p.BeginPath();
            p.MoveTo(P(2.0f, 13.0f));
            p.LineTo(P(14.0f, 13.0f));
            p.Stroke();

            // Upward arrow shaft
            p.BeginPath();
            p.MoveTo(P(8.0f, 11.2f));
            p.LineTo(P(8.0f, 2.8f));
            p.Stroke();

            // Upward arrowhead
            p.BeginPath();
            p.MoveTo(P(4.6f, 6.2f));
            p.LineTo(P(8.0f, 2.8f));
            p.LineTo(P(11.4f, 6.2f));
            p.Stroke();
        }

        private void DrawStaticHazard(Painter2D p, Func<float, float, Vector2> P, Func<float, float> S)
        {
            // Warning triangle outline
            p.BeginPath();
            p.MoveTo(P(8.0f, 2.4f));
            p.LineTo(P(14.2f, 13.6f));
            p.LineTo(P(1.8f, 13.6f));
            p.ClosePath();
            p.Stroke();

            // Exclamation bar
            p.BeginPath();
            p.MoveTo(P(8.0f, 6.2f));
            p.LineTo(P(8.0f, 9.8f));
            p.Stroke();

            // Exclamation dot
            p.BeginPath();
            p.Arc(P(8.0f, 12.0f), S(0.8f), Angle.Degrees(0), Angle.Degrees(360), ArcDirection.Clockwise);
            p.Fill();
        }

        private void DrawRefresh(Painter2D p, Func<float, float, Vector2> P, Func<float, float> S)
        {
            Vector2 center = P(8.0f, 8.0f);
            float r = S(4.8f);

            // Circular arc from 28 deg over bottom to 332 deg (clockwise in screen space)
            p.BeginPath();
            const int steps = 20;
            for (int i = 0; i <= steps; i++)
            {
                float deg = Mathf.Lerp(28f, 332f, (float)i / steps);
                float rad = deg * Mathf.Deg2Rad;
                Vector2 pt = center + new Vector2(Mathf.Cos(rad) * r, Mathf.Sin(rad) * r);
                if (i == 0) p.MoveTo(pt);
                else p.LineTo(pt);
            }
            p.Stroke();

            // Symmetrical, orthogonal arrowhead at the tip (332 deg) pointing down-right
            float endRad = 332f * Mathf.Deg2Rad;
            Vector2 tip = center + new Vector2(Mathf.Cos(endRad) * r, Mathf.Sin(endRad) * r);
            float arm = S(2.8f);

            p.BeginPath();
            p.MoveTo(tip + new Vector2(0f, -arm)); // Upwards (-Y)
            p.LineTo(tip);
            p.LineTo(tip + new Vector2(-arm, 0f)); // Leftwards (-X)
            p.Stroke();
        }

        private void DrawCheckpointBeacon(Painter2D p, Func<float, float, Vector2> P, Func<float, float> S)
        {
            // Base pedestal
            p.BeginPath();
            p.MoveTo(P(3.0f, 13.8f));
            p.LineTo(P(13.0f, 13.8f));
            p.Stroke();

            // Vertical pillar/stem
            p.BeginPath();
            p.MoveTo(P(8.0f, 13.8f));
            p.LineTo(P(8.0f, 7.5f));
            p.Stroke();

            // Diamond lantern cage
            p.BeginPath();
            p.MoveTo(P(8.0f, 2.2f));
            p.LineTo(P(12.0f, 6.2f));
            p.LineTo(P(8.0f, 10.2f));
            p.LineTo(P(4.0f, 6.2f));
            p.ClosePath();
            p.Stroke();

            // Inner glowing ember flame
            p.BeginPath();
            p.Arc(P(8.0f, 6.2f), S(1.2f), Angle.Degrees(0), Angle.Degrees(360), ArcDirection.Clockwise);
            p.Fill();
        }

        private void DrawPatrolSentinel(Painter2D p, Func<float, float, Vector2> P, Func<float, float> S)
        {
            // Sentinel armored head / visor chassis
            p.BeginPath();
            p.MoveTo(P(4.0f, 3.0f));
            p.LineTo(P(12.0f, 3.0f));
            p.LineTo(P(13.5f, 7.5f));
            p.LineTo(P(8.0f, 11.5f));
            p.LineTo(P(2.5f, 7.5f));
            p.ClosePath();
            p.Stroke();

            // Horizontal eye-visor slit
            p.BeginPath();
            p.MoveTo(P(5.2f, 6.5f));
            p.LineTo(P(10.8f, 6.5f));
            p.Stroke();

            // Left-Right patrol motion track underneath
            p.BeginPath();
            p.MoveTo(P(2.0f, 14.0f));
            p.LineTo(P(14.0f, 14.0f));
            p.Stroke();

            // Left arrow
            p.BeginPath();
            p.MoveTo(P(3.8f, 12.5f));
            p.LineTo(P(1.8f, 14.0f));
            p.LineTo(P(3.8f, 15.5f));
            p.Stroke();

            // Right arrow
            p.BeginPath();
            p.MoveTo(P(12.2f, 12.5f));
            p.LineTo(P(14.2f, 14.0f));
            p.LineTo(P(12.2f, 15.5f));
            p.Stroke();
        }

        private void DrawHowToUse(Painter2D p, Func<float, float, Vector2> P, Func<float, float> S)
        {
            // Open Guide Book silhouette with center spine & crisp page lines
            p.BeginPath();
            p.MoveTo(P(8.0f, 4.2f));
            p.LineTo(P(2.2f, 3.0f));
            p.LineTo(P(2.2f, 12.6f));
            p.LineTo(P(8.0f, 13.8f));
            p.LineTo(P(13.8f, 12.6f));
            p.LineTo(P(13.8f, 3.0f));
            p.ClosePath();
            p.Stroke();

            // Center binding spine
            p.BeginPath();
            p.MoveTo(P(8.0f, 4.2f));
            p.LineTo(P(8.0f, 13.8f));
            p.Stroke();

            // Left page detail lines
            p.BeginPath();
            p.MoveTo(P(4.0f, 6.2f));
            p.LineTo(P(6.3f, 6.6f));
            p.MoveTo(P(4.0f, 9.0f));
            p.LineTo(P(6.3f, 9.4f));
            p.Stroke();

            // Right page detail lines
            p.BeginPath();
            p.MoveTo(P(9.7f, 6.6f));
            p.LineTo(P(12.0f, 6.2f));
            p.MoveTo(P(9.7f, 9.4f));
            p.LineTo(P(12.0f, 9.0f));
            p.Stroke();
        }
    }
}
