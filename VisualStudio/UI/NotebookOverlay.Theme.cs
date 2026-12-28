using StationeryPack.Core;
using GearNames = StationeryPack.Core.GearNames;

namespace StationeryPack.UI
{
    public sealed partial class NotebookOverlay
    {
        // Tiled & procedural leather cover / book anatomy textures
        private Texture2D? _leatherGrainTileTex;
        private Texture2D? _leatherSpineLeftTex;
        private Texture2D? _leatherEdgeShadeTopTex;
        private Texture2D? _leatherEdgeShadeBottomTex;
        private Texture2D? _leatherEdgeShadeLeftTex;
        private Texture2D? _leatherEdgeShadeRightTex;
        private Texture2D? _stitchDashHorizTex;
        private Texture2D? _stitchDashVertTex;
        private int _cachedStitchHorizWidth;
        private int _cachedStitchVertHeight;
        private Texture2D? _stitchGrooveTex;
        private Texture2D? _leatherRimSheenTex;
        private Texture2D? _pageStackEdgeRightTex;
        private Texture2D? _pageStackEdgeLeftTex;
        private Texture2D? _pageStackEdgeBottomTex;
        private Texture2D? _ribbonBookmarkTex;
        private Texture2D? _ribbonShadowTex;

        // Framed 9-slice panel & button textures
        private Texture2D? _panelFrameTex;
        private GUIStyle? _panelBoxStyle;
        private Texture2D? _toolbarDividerTex;
        private Texture2D? _btnNormalHoverTex;
        private Texture2D? _btnActiveHoverTex;
        private Texture2D? _btnDangerHoverTex;
        private Texture2D? _btnDangerConfirmHoverTex;
        private Texture2D? _btnInkBlackHoverTex;
        private Texture2D? _btnInkBlueHoverTex;
        private Texture2D? _btnInkRedHoverTex;
        private Texture2D? _btnInkGreenHoverTex;

        // Paired left-padded button styles for buttons carrying a 14x14 mini-icon
        private GUIStyle? _btnIconStyle;
        private GUIStyle? _btnActiveIconStyle;
        private GUIStyle? _btnDangerIconStyle;
        private GUIStyle? _btnDangerConfirmIconStyle;
        private GUIStyle? _btnInkBlackIconStyle;
        private GUIStyle? _btnInkBlueIconStyle;
        private GUIStyle? _btnInkRedIconStyle;
        private GUIStyle? _btnInkGreenIconStyle;

        // Crisp 14x14 procedural mini-icons
        private Texture2D? _iconModeTextTex;
        private Texture2D? _iconModeDrawTex;
        private Texture2D? _iconModeStrikeTex;
        private Texture2D? _iconModeEraseTex;
        private Texture2D? _iconWoodPencilTex;
        private Texture2D? _iconPencilEraserTex;
        private Texture2D? _iconPenBlueTex;
        private Texture2D? _iconPenRedTex;
        private Texture2D? _iconPenBlackTex;
        private Texture2D? _iconPenGreenTex;
        private Texture2D? _iconPenMultiTex;
        private Texture2D? _iconDualEraserTex;
        private Texture2D? _iconSandEraserTex;
        private Texture2D? _iconSewNeedleTex;
        private Texture2D? _iconTearPageTex;
        private Texture2D? _iconSinglePageTex;
        private Texture2D? _iconSpreadPagesTex;
        private Texture2D? _iconSearchTex;
        private Texture2D? _iconDayStampTex;

        private void EnsureThemeResources()
        {
            _leatherGrainTileTex ??= MakeLeatherGrainTileTexture(384, 288);
            _leatherSpineLeftTex ??= MakeSculptedLeftSpineTexture(36, 288);
            _leatherEdgeShadeTopTex ??= MakeVerticalFadeTexture(24, fadeDownward: true, new Color(0.06f, 0.03f, 0.01f, 1f), 0.55f);
            _leatherEdgeShadeBottomTex ??= MakeVerticalFadeTexture(24, fadeDownward: false, new Color(0.05f, 0.02f, 0.01f, 1f), 0.62f);
            _leatherEdgeShadeLeftTex ??= MakeSideShadeTexture(20, darkAtLeft: true, new Color(0.06f, 0.03f, 0.01f, 1f), 0.50f);
            _leatherEdgeShadeRightTex ??= MakeSideShadeTexture(20, darkAtLeft: false, new Color(0.05f, 0.02f, 0.01f, 1f), 0.58f);

            _stitchGrooveTex ??= MakeSolidTex(new Color(0.11f, 0.06f, 0.03f, 0.82f));
            _leatherRimSheenTex ??= MakeSolidTex(new Color(0.54f, 0.34f, 0.20f, 0.45f));

            _pageStackEdgeRightTex ??= MakePageStackEdgeTexture(6, 64, rightSide: true);
            _pageStackEdgeLeftTex ??= MakePageStackEdgeTexture(6, 64, rightSide: false);
            _pageStackEdgeBottomTex ??= MakePageStackBottomTexture(64, 4);

            _ribbonBookmarkTex ??= MakeRibbonBookmarkTexture(24, 44);
            _ribbonShadowTex ??= MakeRibbonShadowTexture(28, 46);

            _panelFrameTex ??= Make9SlicePanelTexture(
                32, 32,
                fillTop: new Color(0.145f, 0.176f, 0.208f, 0.98f),
                fillBottom: new Color(0.106f, 0.129f, 0.153f, 0.98f),
                outerBorder: new Color(0.245f, 0.298f, 0.349f, 1f),
                innerHighlight: new Color(0.205f, 0.251f, 0.294f, 0.85f));
            _toolbarDividerTex ??= MakeSolidTex(new Color(0.22f, 0.27f, 0.31f, 0.65f));

            // 9-slice beveled buttons matching the survival slate / sage / crimson palette
            _btnNormalTex ??= Make9SliceButtonTexture(
                new Color(0.176f, 0.212f, 0.247f, 1f),
                new Color(0.137f, 0.165f, 0.196f, 1f),
                new Color(0.294f, 0.349f, 0.404f, 1f));
            _btnNormalHoverTex ??= Make9SliceButtonTexture(
                new Color(0.224f, 0.267f, 0.310f, 1f),
                new Color(0.176f, 0.212f, 0.247f, 1f),
                new Color(0.400f, 0.471f, 0.537f, 1f));

            _btnActiveTex ??= Make9SliceButtonTexture(
                new Color(0.243f, 0.392f, 0.302f, 1f),
                new Color(0.188f, 0.314f, 0.239f, 1f),
                new Color(0.420f, 0.620f, 0.494f, 1f));
            _btnActiveHoverTex ??= Make9SliceButtonTexture(
                new Color(0.290f, 0.459f, 0.357f, 1f),
                new Color(0.227f, 0.369f, 0.282f, 1f),
                new Color(0.518f, 0.733f, 0.596f, 1f));

            _btnDangerTex ??= Make9SliceButtonTexture(
                new Color(0.478f, 0.169f, 0.176f, 1f),
                new Color(0.376f, 0.125f, 0.133f, 1f),
                new Color(0.667f, 0.278f, 0.290f, 1f));
            _btnDangerHoverTex ??= Make9SliceButtonTexture(
                new Color(0.565f, 0.200f, 0.208f, 1f),
                new Color(0.447f, 0.153f, 0.161f, 1f),
                new Color(0.788f, 0.353f, 0.365f, 1f));

            _btnDangerConfirmTex ??= Make9SliceButtonTexture(
                new Color(0.675f, 0.188f, 0.196f, 1f),
                new Color(0.533f, 0.137f, 0.145f, 1f),
                new Color(0.894f, 0.392f, 0.400f, 1f));
            _btnDangerConfirmHoverTex ??= Make9SliceButtonTexture(
                new Color(0.761f, 0.227f, 0.235f, 1f),
                new Color(0.612f, 0.169f, 0.176f, 1f),
                new Color(0.965f, 0.490f, 0.498f, 1f));

            _btnInkBlackTex ??= Make9SliceButtonTexture(
                new Color(0.165f, 0.184f, 0.216f, 1f),
                new Color(0.118f, 0.133f, 0.157f, 1f),
                new Color(0.353f, 0.392f, 0.447f, 1f));
            _btnInkBlackHoverTex ??= Make9SliceButtonTexture(
                new Color(0.216f, 0.239f, 0.278f, 1f),
                new Color(0.157f, 0.176f, 0.208f, 1f),
                new Color(0.467f, 0.514f, 0.580f, 1f));

            _btnInkBlueTex ??= Make9SliceButtonTexture(
                new Color(0.141f, 0.290f, 0.525f, 1f),
                new Color(0.102f, 0.220f, 0.412f, 1f),
                new Color(0.322f, 0.518f, 0.788f, 1f));
            _btnInkBlueHoverTex ??= Make9SliceButtonTexture(
                new Color(0.180f, 0.353f, 0.620f, 1f),
                new Color(0.133f, 0.267f, 0.490f, 1f),
                new Color(0.427f, 0.631f, 0.898f, 1f));

            _btnInkRedTex ??= Make9SliceButtonTexture(
                new Color(0.553f, 0.161f, 0.180f, 1f),
                new Color(0.431f, 0.118f, 0.133f, 1f),
                new Color(0.776f, 0.306f, 0.329f, 1f));
            _btnInkRedHoverTex ??= Make9SliceButtonTexture(
                new Color(0.643f, 0.196f, 0.216f, 1f),
                new Color(0.506f, 0.145f, 0.161f, 1f),
                new Color(0.878f, 0.392f, 0.416f, 1f));

            _btnInkGreenTex ??= Make9SliceButtonTexture(
                new Color(0.149f, 0.396f, 0.247f, 1f),
                new Color(0.110f, 0.306f, 0.188f, 1f),
                new Color(0.318f, 0.620f, 0.435f, 1f));
            _btnInkGreenHoverTex ??= Make9SliceButtonTexture(
                new Color(0.188f, 0.467f, 0.298f, 1f),
                new Color(0.141f, 0.365f, 0.227f, 1f),
                new Color(0.408f, 0.725f, 0.529f, 1f));

            // Mini-icons (14x14 pixel art with anti-aliased silhouettes)
            _iconModeTextTex ??= MakeTextModeIcon();
            _iconModeDrawTex ??= MakePencilIcon(hasEraserCap: false, shaftCol: new Color(0.86f, 0.68f, 0.31f));
            _iconModeStrikeTex ??= MakeStrikeModeIcon();
            _iconModeEraseTex ??= MakeEraserBlockIcon(
                topCol: new Color(0.92f, 0.88f, 0.86f),
                bottomCol: new Color(0.72f, 0.69f, 0.68f));

            _iconWoodPencilTex ??= MakePencilIcon(hasEraserCap: false, shaftCol: new Color(0.87f, 0.67f, 0.27f));
            _iconPencilEraserTex ??= MakePencilIcon(hasEraserCap: true, shaftCol: new Color(0.85f, 0.64f, 0.26f));
            _iconPenBlueTex ??= MakeBallpointPenIcon(new Color(0.24f, 0.52f, 0.92f), new Color(0.15f, 0.24f, 0.42f));
            _iconPenRedTex ??= MakeBallpointPenIcon(new Color(0.90f, 0.27f, 0.29f), new Color(0.18f, 0.22f, 0.32f));
            _iconPenBlackTex ??= MakeBallpointPenIcon(new Color(0.72f, 0.75f, 0.80f), new Color(0.16f, 0.18f, 0.22f));
            _iconPenGreenTex ??= MakeBallpointPenIcon(new Color(0.25f, 0.78f, 0.45f), new Color(0.15f, 0.25f, 0.24f));
            _iconPenMultiTex ??= MakeMultiPenIcon();
            _iconDualEraserTex ??= MakeEraserBlockIcon(
                topCol: new Color(0.91f, 0.51f, 0.55f),
                bottomCol: new Color(0.35f, 0.56f, 0.82f));
            _iconSandEraserTex ??= MakeEraserBlockIcon(
                topCol: new Color(0.82f, 0.72f, 0.55f),
                bottomCol: new Color(0.66f, 0.56f, 0.41f));

            _iconSewNeedleTex ??= MakeSewNeedleIcon();
            _iconTearPageTex ??= MakeTearPageIcon();
            _iconSinglePageTex ??= MakePageLayoutIcon(twoPages: false);
            _iconSpreadPagesTex ??= MakePageLayoutIcon(twoPages: true);
            _iconSearchTex ??= MakeSearchMagnifierIcon();
            _iconDayStampTex ??= MakeDayStampIcon();
        }

        private void RebuildIconButtonStyles()
        {
            _panelBoxStyle = new GUIStyle(GUI.skin.label)
            {
                border = new RectOffset(3, 3, 3, 3),
                margin = new RectOffset(0, 0, 0, 0),
                padding = new RectOffset(0, 0, 0, 0)
            };
            _panelBoxStyle.normal.background = _panelFrameTex;

            _btnIconStyle = MakeIconPaddedStyle(_btnStyle);
            _btnActiveIconStyle = MakeIconPaddedStyle(_btnActiveStyle);
            _btnDangerIconStyle = MakeIconPaddedStyle(_btnDangerStyle);
            _btnDangerConfirmIconStyle = MakeIconPaddedStyle(_btnDangerConfirmStyle);
            _btnInkBlackIconStyle = MakeIconPaddedStyle(_btnInkBlackStyle);
            _btnInkBlueIconStyle = MakeIconPaddedStyle(_btnInkBlueStyle);
            _btnInkRedIconStyle = MakeIconPaddedStyle(_btnInkRedStyle);
            _btnInkGreenIconStyle = MakeIconPaddedStyle(_btnInkGreenStyle);
        }

        private void DrawFramedPanel(Rect rect)
        {
            if (_panelBoxStyle != null && _panelFrameTex != null)
            {
                GUI.Label(rect, string.Empty, _panelBoxStyle);
            }
            else if (_toolbarBgTex != null)
            {
                GUI.DrawTexture(rect, _toolbarBgTex);
            }
        }

        private static GUIStyle? MakeIconPaddedStyle(GUIStyle? baseStyle)
        {
            if (baseStyle == null)
            {
                return null;
            }

            return new GUIStyle(baseStyle)
            {
                padding = new RectOffset(25, 9, 3, 3)
            };
        }

        private GUIStyle? ResolveIconVariantStyle(GUIStyle? style)
        {
            if (style == null) return _btnIconStyle;
            if (ReferenceEquals(style, _btnActiveStyle)) return _btnActiveIconStyle;
            if (ReferenceEquals(style, _btnDangerStyle)) return _btnDangerIconStyle;
            if (ReferenceEquals(style, _btnDangerConfirmStyle)) return _btnDangerConfirmIconStyle;
            if (ReferenceEquals(style, _btnInkBlackStyle)) return _btnInkBlackIconStyle;
            if (ReferenceEquals(style, _btnInkBlueStyle)) return _btnInkBlueIconStyle;
            if (ReferenceEquals(style, _btnInkRedStyle)) return _btnInkRedIconStyle;
            if (ReferenceEquals(style, _btnInkGreenStyle)) return _btnInkGreenIconStyle;
            return _btnIconStyle;
        }

        private Texture2D? GetToolMiniIcon(string? gearName)
        {
            string n = GearNames.Normalize(gearName);
            if (GearNames.EqualsGear(n, GearNames.Pencil)) return _iconWoodPencilTex;
            if (GearNames.EqualsGear(n, GearNames.PencilEraser)) return _iconPencilEraserTex;
            if (GearNames.EqualsGear(n, GearNames.PenBlue)) return _iconPenBlueTex;
            if (GearNames.EqualsGear(n, GearNames.PenRed)) return _iconPenRedTex;
            if (GearNames.EqualsGear(n, GearNames.PenBlack)) return _iconPenBlackTex;
            if (GearNames.EqualsGear(n, GearNames.PenGreen)) return _iconPenGreenTex;
            if (GearNames.EqualsGear(n, GearNames.PenMulti)) return _iconPenMultiTex;
            if (GearNames.EqualsGear(n, GearNames.EraserDual)) return _iconDualEraserTex;
            if (GearNames.EqualsGear(n, GearNames.EraserSand)) return _iconSandEraserTex;
            return null;
        }

        private Texture2D? GetModeMiniIcon(NotebookEditTool tool) => tool switch
        {
            NotebookEditTool.WriteText => _iconModeTextTex,
            NotebookEditTool.FreehandDraw => _iconModeDrawTex,
            NotebookEditTool.StrikeThrough => _iconModeStrikeTex,
            NotebookEditTool.Erase => _iconModeEraseTex,
            _ => null
        };

        private void RenderDetailedLeatherCover(Rect bodyRect, bool isSpreadMode)
        {
            // 1. High-resolution pebble-grain cured leather base (drawn via IL2CPP-safe GUI.DrawTexture)
            if (_leatherGrainTileTex != null)
            {
                GUI.DrawTexture(bodyRect, _leatherGrainTileTex);
            }
            else if (_leatherTex != null)
            {
                GUI.DrawTexture(bodyRect, _leatherTex);
            }

            // 2. Burnished edge vignette around all 4 leather edges
            if (_leatherEdgeShadeTopTex != null)
            {
                GUI.DrawTexture(new Rect(bodyRect.x, bodyRect.y, bodyRect.width, 16f), _leatherEdgeShadeTopTex);
            }
            if (_leatherEdgeShadeBottomTex != null)
            {
                GUI.DrawTexture(new Rect(bodyRect.x, bodyRect.yMax - 18f, bodyRect.width, 18f), _leatherEdgeShadeBottomTex);
            }
            if (_leatherEdgeShadeLeftTex != null)
            {
                GUI.DrawTexture(new Rect(bodyRect.x, bodyRect.y, 16f, bodyRect.height), _leatherEdgeShadeLeftTex);
            }
            if (_leatherEdgeShadeRightTex != null)
            {
                GUI.DrawTexture(new Rect(bodyRect.xMax - 16f, bodyRect.y, 16f, bodyRect.height), _leatherEdgeShadeRightTex);
            }

            // 3. Outer dark leather bevel border (1px dark rim + 1px warm inner highlight)
            DrawOuterLeatherRim(bodyRect);

            if (!isSpreadMode)
            {
                // Sculpted cylindrical left binding spine roll + vertical spine stitch line
                Rect spineRoll = new(bodyRect.x + 2f, bodyRect.y + 2f, 32f, bodyRect.height - 4f);
                if (_leatherSpineLeftTex != null)
                {
                    GUI.DrawTexture(spineRoll, _leatherSpineLeftTex);
                }

                // Perimeter saddle stitching to the right of the sculpted spine
                DrawSaddleStitchPerimeter(
                    new Rect(spineRoll.xMax + 1f, bodyRect.y + 5f, bodyRect.xMax - spineRoll.xMax - 7f, bodyRect.height - 10f),
                    drawLeftEdge: true,
                    centerFoldDipX: -1f);
            }
            else
            {
                float centerX = Mathf.Round(bodyRect.x + bodyRect.width * 0.5f);
                DrawSaddleStitchPerimeter(
                    new Rect(bodyRect.x + 6f, bodyRect.y + 5f, bodyRect.width - 12f, bodyRect.height - 10f),
                    drawLeftEdge: true,
                    centerFoldDipX: centerX);
            }
        }

        private void DrawOuterLeatherRim(Rect rect)
        {
            if (_stitchGrooveTex == null)
            {
                return;
            }

            // Dark outer burnished rim
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2f), _stitchGrooveTex);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f), _stitchGrooveTex);
            GUI.DrawTexture(new Rect(rect.x, rect.y, 2f, rect.height), _stitchGrooveTex);
            GUI.DrawTexture(new Rect(rect.xMax - 2f, rect.y, 2f, rect.height), _stitchGrooveTex);

            if (_leatherRimSheenTex != null)
            {
                GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, 1f), _leatherRimSheenTex);
            }
        }

        private void EnsureStitchStripLengths(int horizWidth, int vertHeight)
        {
            int safeW = Math.Clamp(horizWidth, 32, 2400);
            int safeH = Math.Clamp(vertHeight, 32, 1600);

            if (_stitchDashHorizTex == null || _cachedStitchHorizWidth != safeW)
            {
                DestroyTex(ref _stitchDashHorizTex);
                _stitchDashHorizTex = MakeBakedStitchStripTexture(safeW, horizontal: true);
                _cachedStitchHorizWidth = safeW;
            }

            if (_stitchDashVertTex == null || _cachedStitchVertHeight != safeH)
            {
                DestroyTex(ref _stitchDashVertTex);
                _stitchDashVertTex = MakeBakedStitchStripTexture(safeH, horizontal: false);
                _cachedStitchVertHeight = safeH;
            }
        }

        private void DrawSaddleStitchPerimeter(Rect stitchRect, bool drawLeftEdge, float centerFoldDipX)
        {
            if (_stitchGrooveTex == null)
            {
                return;
            }

            EnsureStitchStripLengths(Mathf.RoundToInt(stitchRect.width), Mathf.RoundToInt(stitchRect.height));
            if (_stitchDashHorizTex == null || _stitchDashVertTex == null)
            {
                return;
            }

            // Recessed leather stitch channel (1px dark groove)
            GUI.DrawTexture(new Rect(stitchRect.x, stitchRect.y + 1f, stitchRect.width, 2f), _stitchGrooveTex);
            GUI.DrawTexture(new Rect(stitchRect.x, stitchRect.yMax - 3f, stitchRect.width, 2f), _stitchGrooveTex);
            GUI.DrawTexture(new Rect(stitchRect.xMax - 3f, stitchRect.y, 2f, stitchRect.height), _stitchGrooveTex);
            if (drawLeftEdge)
            {
                GUI.DrawTexture(new Rect(stitchRect.x + 1f, stitchRect.y, 2f, stitchRect.height), _stitchGrooveTex);
            }

            // Exact-length 1:1 pixel wax-thread stitch strips drawn via IL2CPP-safe GUI.DrawTexture
            GUI.DrawTexture(new Rect(stitchRect.x, stitchRect.y, stitchRect.width, 4f), _stitchDashHorizTex);
            GUI.DrawTexture(new Rect(stitchRect.x, stitchRect.yMax - 4f, stitchRect.width, 4f), _stitchDashHorizTex);
            GUI.DrawTexture(new Rect(stitchRect.xMax - 4f, stitchRect.y, 4f, stitchRect.height), _stitchDashVertTex);
            if (drawLeftEdge)
            {
                GUI.DrawTexture(new Rect(stitchRect.x, stitchRect.y, 4f, stitchRect.height), _stitchDashVertTex);
            }

            // Realistic binding fold notch at top-center & bottom-center of open cover
            if (centerFoldDipX > stitchRect.x + 40f && centerFoldDipX < stitchRect.xMax - 40f)
            {
                GUI.DrawTexture(new Rect(centerFoldDipX - 18f, stitchRect.y - 3f, 36f, 5f), _stitchGrooveTex);
                GUI.DrawTexture(new Rect(centerFoldDipX - 18f, stitchRect.yMax - 2f, 36f, 5f), _stitchGrooveTex);
            }
        }

        private void RenderPageStackBackdrop(Rect sheetRect, int totalPages, bool showLeftStack, bool showRightStack)
        {
            // Ambient drop shadow cast by the paper block onto the leather cover
            if (_leatherEdgeShadeTopTex != null)
            {
                GUI.DrawTexture(new Rect(sheetRect.x - 2f, sheetRect.yMax, sheetRect.width + 8f, 9f), _leatherEdgeShadeTopTex);
            }
            if (_creaseShadowRightTex != null && showRightStack)
            {
                GUI.DrawTexture(new Rect(sheetRect.xMax, sheetRect.y + 1f, 10f, sheetRect.height + 4f), _creaseShadowRightTex);
            }
            if (_creaseShadowLeftTex != null && showLeftStack)
            {
                GUI.DrawTexture(new Rect(sheetRect.x - 10f, sheetRect.y + 1f, 10f, sheetRect.height + 4f), _creaseShadowLeftTex);
            }

            if (totalPages <= 1)
            {
                return;
            }

            float stackDepth = totalPages >= 40 ? 6f : (totalPages >= 16 ? 5f : 3f);

            if (showRightStack && _pageStackEdgeRightTex != null)
            {
                GUI.DrawTexture(
                    new Rect(sheetRect.xMax, sheetRect.y + 2f, stackDepth, sheetRect.height - 1f),
                    _pageStackEdgeRightTex);
            }

            if (showLeftStack && _pageStackEdgeLeftTex != null)
            {
                GUI.DrawTexture(
                    new Rect(sheetRect.x - stackDepth, sheetRect.y + 2f, stackDepth, sheetRect.height - 1f),
                    _pageStackEdgeLeftTex);
            }

            if (_pageStackEdgeBottomTex != null)
            {
                float leftExt = showLeftStack ? stackDepth * 0.5f : 0f;
                float rightExt = showRightStack ? stackDepth : 0f;
                GUI.DrawTexture(
                    new Rect(sheetRect.x - leftExt + 2f, sheetRect.yMax, sheetRect.width + leftExt + rightExt - 2f, 4f),
                    _pageStackEdgeBottomTex);
            }
        }

        private Rect ComputeBookmarkRibbonRect(Rect bodyRect, bool isSpreadMode, out bool hasBookmark, out bool isOnBookmarkedPage)
        {
            hasBookmark = false;
            isOnBookmarkedPage = false;

            if (_isTornPageMode || _activeNotebook is not { HasPages: true })
            {
                return Rect.zero;
            }

            hasBookmark = _activeNotebook.HasValidBookmark;
            isOnBookmarkedPage = hasBookmark && _activeNotebook.BookmarkedPageIndex == _activeNotebook.CurrentPageIndex;

            float ribbonW = 22f;
            float ribbonH = !hasBookmark ? 22f : (isOnBookmarkedPage ? 36f : 31f);
            float ribbonX = isSpreadMode
                ? Mathf.Round(bodyRect.x + (bodyRect.width - ribbonW) * 0.5f)
                : Mathf.Round(bodyRect.x + bodyRect.width * 0.51f - ribbonW * 0.5f);
            float ribbonY = bodyRect.yMax - 14f;

            return new Rect(ribbonX, ribbonY, ribbonW, ribbonH);
        }

        private void HandleBookmarkRibbonInput(Rect bodyRect, bool isSpreadMode)
        {
            Rect ribbonRect = ComputeBookmarkRibbonRect(bodyRect, isSpreadMode, out _, out _);
            if (ribbonRect.width <= 0f)
            {
                return;
            }

            Rect hitRect = new(ribbonRect.x - 4f, ribbonRect.y - 3f, ribbonRect.width + 8f, ribbonRect.height + 6f);
            Event? ev = Event.current;
            if (ev != null && ev.type == EventType.MouseDown && hitRect.Contains(ev.mousePosition))
            {
                if (ev.button == 0)
                {
                    HandleBookmarkRibbonLeftClick();
                    ev.Use();
                }
                else if (ev.button == 1)
                {
                    HandleToggleOrMoveBookmarkOnCurrentPage();
                    ev.Use();
                }
            }
        }

        private void RenderSheetTopBookmarkMarker(Rect sheetRect, bool isBookmarkedSheet)
        {
            if (!isBookmarkedSheet || _ribbonBookmarkTex == null)
            {
                return;
            }

            Rect topTabRect = new(Mathf.Round(sheetRect.xMax - 36f), sheetRect.y, 14f, 20f);
            if (_ribbonShadowTex != null)
            {
                GUI.DrawTexture(new Rect(topTabRect.x + 1f, topTabRect.y, topTabRect.width + 3f, topTabRect.height + 1f), _ribbonShadowTex);
            }

            GUI.DrawTexture(topTabRect, _ribbonBookmarkTex);
            if (_selectionOutlineTex != null)
            {
                GUI.DrawTexture(new Rect(topTabRect.x + 2f, topTabRect.y + 3f, topTabRect.width - 4f, 2f), _selectionOutlineTex);
            }
        }

        private void RenderBookmarkRibbonTail(Rect bodyRect, bool isSpreadMode)
        {
            if (_ribbonBookmarkTex == null || _activeNotebook is not { HasPages: true })
            {
                return;
            }

            Rect ribbonRect = ComputeBookmarkRibbonRect(bodyRect, isSpreadMode, out bool hasBookmark, out bool isOnBookmarkedPage);
            if (ribbonRect.width <= 0f)
            {
                return;
            }

            Rect hitRect = new(ribbonRect.x - 4f, ribbonRect.y - 3f, ribbonRect.width + 8f, ribbonRect.height + 6f);
            bool hovered = GUI.enabled && !IsAnyDropdownOpen && hitRect.Contains(GetMouseGuiPosition());
            if (hovered)
            {
                _hoveringAnyButtonThisFrame = true;
            }

            if (_ribbonShadowTex != null)
            {
                GUI.DrawTexture(
                    new Rect(ribbonRect.x + 2f, ribbonRect.y + 1f, ribbonRect.width + 4f, ribbonRect.height),
                    _ribbonShadowTex);
            }

            Color prevCol = GUI.color;
            if (!hasBookmark)
            {
                GUI.color = hovered
                    ? new Color(0.96f, 0.90f, 0.90f, 0.95f)
                    : new Color(0.76f, 0.70f, 0.70f, 0.72f);
            }
            else if (hovered)
            {
                GUI.color = Color.white;
            }
            else
            {
                GUI.color = isOnBookmarkedPage
                    ? Color.white
                    : new Color(0.93f, 0.91f, 0.91f, 0.98f);
            }

            GUI.DrawTexture(ribbonRect, _ribbonBookmarkTex);
            GUI.color = prevCol;

            if (hasBookmark)
            {
                if (isOnBookmarkedPage && _selectionOutlineTex != null)
                {
                    GUI.DrawTexture(new Rect(ribbonRect.x + 3f, ribbonRect.y + 2f, ribbonRect.width - 6f, 2f), _selectionOutlineTex);
                }

                int oneBasedBookmark = _activeNotebook.BookmarkedPageIndex + 1;
                if (_cachedRibbonBadgeNumber != oneBasedBookmark)
                {
                    _cachedRibbonBadgeNumber = oneBasedBookmark;
                    _cachedRibbonBadgeString = oneBasedBookmark.ToString();
                }

                if (_ribbonBadgeStyle != null)
                {
                    GUI.Label(
                        new Rect(ribbonRect.x - 4f, ribbonRect.y + 5f, ribbonRect.width + 8f, 16f),
                        _cachedRibbonBadgeString,
                        _ribbonBadgeStyle);
                }
            }

            if (hovered && _statusStyle != null)
            {
                int hintPage = hasBookmark ? _activeNotebook.BookmarkedPageIndex + 1 : 0;
                if (_cachedRibbonHintPage != hintPage ||
                    _cachedRibbonHintActive != isOnBookmarkedPage ||
                    _cachedRibbonHintRu != _isRussianUi)
                {
                    _cachedRibbonHintPage = hintPage;
                    _cachedRibbonHintActive = isOnBookmarkedPage;
                    _cachedRibbonHintRu = _isRussianUi;
                    _cachedRibbonHintText = NotebookLocalization.BookmarkRibbonHoverHint(
                        hintPage,
                        isOnBookmarkedPage,
                        _isRussianUi);
                }

                _measureGuiContent.text = _cachedRibbonHintText;
                float textW = _statusStyle.CalcSize(_measureGuiContent).x;
                _measureGuiContent.text = string.Empty;

                float pillW = Mathf.Clamp(Mathf.Ceil(textW) + 24f, 180f, bodyRect.width - 24f);
                float pillH = 26f;
                float pillX = Mathf.Clamp(
                    Mathf.Round(ribbonRect.center.x - pillW * 0.5f),
                    bodyRect.x + 12f,
                    bodyRect.xMax - pillW - 12f);
                float pillY = bodyRect.yMax - pillH - 18f;

                Rect pillRect = new(pillX, pillY, pillW, pillH);
                DrawDropdownFrame(pillRect);
                GUI.Label(pillRect, _cachedRibbonHintText, _statusStyle);
            }
        }

        private static Texture2D MakeLeatherGrainTileTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color[w * h];
            Color baseLeather = new(0.305f, 0.180f, 0.102f, 1f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    // Multi-octave tileable value noise + subtle pebble cellular modulation
                    float fine = TileableHash01(x, y, w, h, 1) - 0.5f;
                    float med = SampleSmoothTileNoise(x * 0.25f, y * 0.25f, w / 4, h / 4, 7) - 0.5f;
                    float coarse = SampleSmoothTileNoise(x * 0.0625f, y * 0.0625f, w / 16, h / 16, 19) - 0.5f;

                    // Subtle diagonal wear grain
                    float crease = Mathf.Sin((x + y * 2) * (Mathf.PI * 2f / w)) * 0.010f;
                    float delta = fine * 0.022f + med * 0.042f + coarse * 0.048f + crease;

                    pixels[y * w + x] = new Color(
                        Mathf.Clamp01(baseLeather.r + delta * 1.10f),
                        Mathf.Clamp01(baseLeather.g + delta * 0.72f),
                        Mathf.Clamp01(baseLeather.b + delta * 0.45f),
                        1f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        private static Texture2D MakeSculptedLeftSpineTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                // Occasional horizontal leather compression creases along the spine roll
                float ribWave = Mathf.Sin(y * (Mathf.PI * 2f / h) * 3f) * 0.015f
                              + Mathf.Sin(y * (Mathf.PI * 2f / h) * 7f + 1.3f) * 0.010f;

                for (int x = 0; x < w; x++)
                {
                    float t = x / (float)(w - 1); // 0 = outer left edge, 1 = inner channel next to pages
                    float grain = (TileableHash01(x, y, w, h, 31) - 0.5f) * 0.024f;

                    // Cylindrical 3D shading: dark outer curve -> warm rounded highlight at t=0.32 -> deep recessed groove at t=0.86..0.95
                    float profile;
                    if (t < 0.34f)
                    {
                        profile = Mathf.Lerp(0.62f, 1.24f, Mathf.SmoothStep(0f, 1f, t / 0.34f));
                    }
                    else if (t < 0.80f)
                    {
                        profile = Mathf.Lerp(1.24f, 0.76f, Mathf.SmoothStep(0f, 1f, (t - 0.34f) / 0.46f));
                    }
                    else if (t < 0.92f)
                    {
                        // Deep spine fold groove
                        profile = Mathf.Lerp(0.76f, 0.36f, (t - 0.80f) / 0.12f);
                    }
                    else
                    {
                        profile = Mathf.Lerp(0.36f, 0.65f, (t - 0.92f) / 0.08f);
                    }

                    float r = 0.29f * profile + grain + ribWave;
                    float g = 0.17f * profile + grain * 0.7f + ribWave * 0.6f;
                    float b = 0.095f * profile + grain * 0.45f;

                    pixels[y * w + x] = new Color(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b), 1f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        private static Texture2D MakeBakedStitchStripTexture(int pixelLength, bool horizontal)
        {
            int w = horizontal ? pixelLength : 4;
            int h = horizontal ? 4 : pixelLength;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point
            };

            Color clear = Color.clear;
            Color hole = new(0.08f, 0.04f, 0.02f, 0.92f);
            Color threadMain = new(0.75f, 0.60f, 0.41f, 0.96f);
            Color threadShade = new(0.56f, 0.43f, 0.28f, 0.94f);

            var pixels = new Color[w * h];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = clear;
            }

            const int margin = 4;
            for (int pos = margin; pos < pixelLength - margin; pos++)
            {
                int step = (pos - margin) % 12;
                Color c = clear;
                if (step == 1 || step == 8)
                {
                    c = hole;
                }
                else if (step >= 2 && step <= 7)
                {
                    c = (step == 2 || step == 7) ? threadShade : threadMain;
                }

                if (c.a <= 0f)
                {
                    continue;
                }

                if (horizontal)
                {
                    pixels[1 * w + pos] = c;
                    pixels[2 * w + pos] = c == threadMain ? threadShade : c;
                }
                else
                {
                    pixels[pos * w + 1] = c;
                    pixels[pos * w + 2] = c == threadMain ? threadShade : c;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        private static Texture2D MakePageStackEdgeTexture(int w, int h, bool rightSide)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point
            };

            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float grain = (((y * 37) & 7) - 3.5f) * 0.004f;
                for (int x = 0; x < w; x++)
                {
                    int idxFromSheet = rightSide ? x : (w - 1 - x);
                    bool pageSep = (idxFromSheet % 2) == 1;
                    float shade = 1f - (idxFromSheet / (float)Math.Max(1, w)) * 0.16f;
                    Color baseCol = pageSep
                        ? new Color(0.56f, 0.51f, 0.43f, 1f)
                        : new Color((0.86f + grain) * shade, (0.82f + grain) * shade, (0.73f + grain) * shade, 1f);
                    pixels[y * w + x] = baseCol;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        private static Texture2D MakePageStackBottomTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point
            };

            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                int distFromSheet = (h - 1) - y;
                bool sep = (distFromSheet % 2) == 1;
                float shade = 1f - (distFromSheet / (float)Math.Max(1, h)) * 0.18f;
                Color rowCol = sep
                    ? new Color(0.54f, 0.49f, 0.41f, 1f)
                    : new Color(0.84f * shade, 0.80f * shade, 0.71f * shade, 1f);

                for (int x = 0; x < w; x++)
                {
                    pixels[y * w + x] = rowCol;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        private static Texture2D MakeRibbonBookmarkTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color[w * h];
            float halfW = (w - 1) * 0.5f;
            int notchHeight = 9;

            for (int y = 0; y < h; y++)
            {
                // y=0 is bottom tip (swallowtail V-cutout), y=h-1 is tucked under pages
                float topShadow = y > h - 7 ? Mathf.Lerp(1f, 0.55f, (y - (h - 7)) / 6f) : 1f;
                bool weaveRow = (y & 1) == 0;

                for (int x = 0; x < w; x++)
                {
                    if (x == 0 || x == w - 1)
                    {
                        pixels[y * w + x] = Color.clear;
                        continue;
                    }

                    float distFromCenter = MathF.Abs(x - halfW);
                    // Swallowtail V-notch cutout at bottom tip
                    if (y < notchHeight)
                    {
                        float requiredDist = (1f - y / (float)notchHeight) * (halfW - 1.5f);
                        if (distFromCenter < requiredDist)
                        {
                            pixels[y * w + x] = Color.clear;
                            continue;
                        }
                    }

                    float edgeHighlight = 1f - 0.16f * (1f - distFromCenter / halfW);
                    if (x == 1 || x == w - 2)
                    {
                        edgeHighlight *= 0.78f; // crisp woven selvedge border
                    }

                    float weave = weaveRow ? 1.03f : 0.97f;
                    float factor = topShadow * edgeHighlight * weave;

                    pixels[y * w + x] = new Color(
                        Mathf.Clamp01(0.54f * factor),
                        Mathf.Clamp01(0.145f * factor),
                        Mathf.Clamp01(0.165f * factor),
                        1f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        private static Texture2D MakeRibbonShadowTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color[w * h];
            float halfW = (w - 1) * 0.5f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = MathF.Abs(x - halfW) / halfW;
                    float ny = y < 8 ? y / 8f : 1f;
                    float alpha = Mathf.Clamp01((1f - nx * nx) * ny) * 0.42f;
                    pixels[y * w + x] = new Color(0.03f, 0.02f, 0.02f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        private static Texture2D Make9SlicePanelTexture(
            int w,
            int h,
            Color fillTop,
            Color fillBottom,
            Color outerBorder,
            Color innerHighlight)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float vt = y / (float)(h - 1); // 0 = bottom, 1 = top
                Color rowFill = Color.Lerp(fillBottom, fillTop, vt);

                for (int x = 0; x < w; x++)
                {
                    bool isOuter = x == 0 || x == w - 1 || y == 0 || y == h - 1;
                    bool isTopInner = y == h - 2 && x > 0 && x < w - 1;
                    bool isBottomInner = y == 1 && x > 0 && x < w - 1;

                    if (isOuter)
                    {
                        pixels[y * w + x] = outerBorder;
                    }
                    else if (isTopInner)
                    {
                        pixels[y * w + x] = innerHighlight;
                    }
                    else if (isBottomInner)
                    {
                        pixels[y * w + x] = new Color(rowFill.r * 0.72f, rowFill.g * 0.72f, rowFill.b * 0.72f, rowFill.a);
                    }
                    else
                    {
                        float noise = (((x * 73 ^ y * 139) & 15) - 7.5f) * 0.0018f;
                        pixels[y * w + x] = new Color(
                            Mathf.Clamp01(rowFill.r + noise),
                            Mathf.Clamp01(rowFill.g + noise),
                            Mathf.Clamp01(rowFill.b + noise),
                            rowFill.a);
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        private static Texture2D Make9SliceButtonTexture(Color topFill, Color bottomFill, Color borderCol)
        {
            const int size = 20;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point
            };

            var pixels = new Color[size * size];
            Color topSheen = Color.Lerp(topFill, Color.white, 0.14f);
            Color bottomShade = new(bottomFill.r * 0.78f, bottomFill.g * 0.78f, bottomFill.b * 0.78f, 1f);

            for (int y = 0; y < size; y++)
            {
                float vt = y / (float)(size - 1);
                Color grad = Color.Lerp(bottomFill, topFill, vt);

                for (int x = 0; x < size; x++)
                {
                    int dx = Mathf.Min(x, size - 1 - x);
                    int dy = Mathf.Min(y, size - 1 - y);

                    // Clean 2px roundedchamfer corner
                    if (dx == 0 && dy == 0)
                    {
                        pixels[y * size + x] = Color.clear;
                        continue;
                    }

                    if ((dx == 1 && dy == 0) || (dx == 0 && dy == 1))
                    {
                        pixels[y * size + x] = new Color(borderCol.r, borderCol.g, borderCol.b, 0.55f);
                        continue;
                    }

                    if (dx == 0 || dy == 0 || (dx == 1 && dy == 1))
                    {
                        pixels[y * size + x] = borderCol;
                        continue;
                    }

                    if (y == size - 2)
                    {
                        pixels[y * size + x] = topSheen;
                    }
                    else if (y == 1)
                    {
                        pixels[y * size + x] = bottomShade;
                    }
                    else
                    {
                        pixels[y * size + x] = grad;
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        private static Texture2D MakeVerticalFadeTexture(int h, bool fadeDownward, Color baseColor, float maxAlpha)
        {
            var tex = new Texture2D(2, h, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color[2 * h];
            for (int y = 0; y < h; y++)
            {
                // Unity Texture2D y=0 is bottom, y=h-1 is top
                float tFromTop = 1f - (y / (float)(h - 1));
                float strength = fadeDownward ? (1f - tFromTop) : tFromTop;
                float a = Mathf.Pow(strength, 1.8f) * maxAlpha;
                Color c = new(baseColor.r, baseColor.g, baseColor.b, a);
                pixels[y * 2] = c;
                pixels[y * 2 + 1] = c;
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        private static Texture2D MakeSideShadeTexture(int w, bool darkAtLeft, Color baseColor, float maxAlpha)
        {
            var tex = new Texture2D(w, 2, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color[w * 2];
            for (int x = 0; x < w; x++)
            {
                float t = x / (float)(w - 1);
                float strength = darkAtLeft ? (1f - t) : t;
                float a = Mathf.Pow(strength, 1.8f) * maxAlpha;
                Color c = new(baseColor.r, baseColor.g, baseColor.b, a);
                pixels[x] = c;
                pixels[w + x] = c;
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        private static float TileableHash01(int x, int y, int periodW, int periodH, int seed)
        {
            int wx = ((x % periodW) + periodW) % periodW;
            int wy = ((y % periodH) + periodH) % periodH;
            int h = wx * 374761393 + wy * 668265263 + seed * 1442695041;
            h = (h ^ (h >> 13)) * 1274126177;
            h ^= h >> 16;
            return (h & 0x7FFF) / 32767f;
        }

        private static float SampleSmoothTileNoise(float fx, float fy, int periodW, int periodH, int seed)
        {
            int pW = Math.Max(2, periodW);
            int pH = Math.Max(2, periodH);
            int x0 = Mathf.FloorToInt(fx);
            int y0 = Mathf.FloorToInt(fy);
            float tx = fx - x0;
            float ty = fy - y0;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);

            float c00 = TileableHash01(x0, y0, pW, pH, seed);
            float c10 = TileableHash01(x0 + 1, y0, pW, pH, seed);
            float c01 = TileableHash01(x0, y0 + 1, pW, pH, seed);
            float c11 = TileableHash01(x0 + 1, y0 + 1, pW, pH, seed);

            return Mathf.Lerp(Mathf.Lerp(c00, c10, tx), Mathf.Lerp(c01, c11, tx), ty);
        }

        // =====================================================================
        // Procedural 14x14 Mini-Icons
        // =====================================================================

        private static Texture2D BuildGridIcon(string[] rows, Func<char, Color> palette)
        {
            const int size = 14;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color[size * size];
            for (int r = 0; r < size; r++)
            {
                string row = r < rows.Length ? rows[r] : string.Empty;
                int texY = size - 1 - r;
                for (int x = 0; x < size; x++)
                {
                    char ch = x < row.Length ? row[x] : ' ';
                    pixels[texY * size + x] = ch == ' ' ? Color.clear : palette(ch);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return tex;
        }

        private static Texture2D MakeTextModeIcon()
        {
            Color main = new(0.95f, 0.96f, 0.97f, 1f);
            Color soft = new(0.80f, 0.84f, 0.88f, 0.85f);
            string[] rows =
            {
                "              ",
                "  ##########  ",
                "  ##  ##  ##  ",
                "  .   ##   .  ",
                "      ##      ",
                "      ##      ",
                "      ##      ",
                "      ##      ",
                "      ##      ",
                "      ##      ",
                "      ##      ",
                "    ######    ",
                "              ",
                "              "
            };
            return BuildGridIcon(rows, c => c == '#' ? main : soft);
        }

        private static Texture2D MakeStrikeModeIcon()
        {
            Color main = new(0.92f, 0.94f, 0.96f, 1f);
            Color bar = new(0.94f, 0.56f, 0.52f, 1f);
            string[] rows =
            {
                "              ",
                "    ######    ",
                "   ##    ##   ",
                "   ##         ",
                "    ###       ",
                "              ",
                " ============ ",
                " ============ ",
                "        ###   ",
                "          ##  ",
                "   ##    ##   ",
                "    ######    ",
                "              ",
                "              "
            };
            return BuildGridIcon(rows, c => c == '=' ? bar : main);
        }

        private static Texture2D MakePencilIcon(bool hasEraserCap, Color shaftCol)
        {
            Color shaftShade = new(shaftCol.r * 0.76f, shaftCol.g * 0.76f, shaftCol.b * 0.76f, 1f);
            Color woodCone = new(0.89f, 0.77f, 0.58f, 1f);
            Color graphite = new(0.24f, 0.26f, 0.29f, 1f);
            Color ferrule = new(0.75f, 0.78f, 0.82f, 1f);
            Color pinkEraser = new(0.92f, 0.52f, 0.56f, 1f);

            string[] rows = hasEraserCap
                ? new[]
                {
                    "              ",
                    "          ee  ",
                    "         eee  ",
                    "        fffe  ",
                    "       ssff   ",
                    "      ssSS    ",
                    "     ssSS     ",
                    "    ssSS      ",
                    "   ssSS       ",
                    "  wwSS        ",
                    "  www         ",
                    " ggw          ",
                    " gg           ",
                    "              "
                }
                : new[]
                {
                    "              ",
                    "          ss  ",
                    "         ssS  ",
                    "        ssSS  ",
                    "       ssSS   ",
                    "      ssSS    ",
                    "     ssSS     ",
                    "    ssSS      ",
                    "   ssSS       ",
                    "  wwSS        ",
                    "  www         ",
                    " ggw          ",
                    " gg           ",
                    "              "
                };

            return BuildGridIcon(rows, c => c switch
            {
                'e' => pinkEraser,
                'f' => ferrule,
                's' => shaftCol,
                'S' => shaftShade,
                'w' => woodCone,
                'g' => graphite,
                _ => Color.clear
            });
        }

        private static Texture2D MakeBallpointPenIcon(Color capColor, Color barrelColor)
        {
            Color capHi = Color.Lerp(capColor, Color.white, 0.25f);
            Color barrelHi = Color.Lerp(barrelColor, Color.white, 0.22f);
            Color silver = new(0.82f, 0.85f, 0.89f, 1f);

            string[] rows =
            {
                "              ",
                "          CC  ",
                "        cCCC  ",
                "       cCCC   ",
                "        CCC   ",
                "       mmC    ",
                "      bBmm    ",
                "     bBB      ",
                "    bBB       ",
                "   bBB        ",
                "  mmB         ",
                " mmm          ",
                " CC           ",
                "              "
            };

            return BuildGridIcon(rows, c => c switch
            {
                'C' => capColor,
                'c' => capHi,
                'b' => barrelHi,
                'B' => barrelColor,
                'm' => silver,
                _ => Color.clear
            });
        }

        private static Texture2D MakeMultiPenIcon()
        {
            Color silverHi = new(0.88f, 0.90f, 0.94f, 1f);
            Color barrel = new(0.32f, 0.37f, 0.45f, 1f);
            Color red = new(0.92f, 0.28f, 0.30f, 1f);
            Color blue = new(0.28f, 0.56f, 0.95f, 1f);
            Color green = new(0.26f, 0.80f, 0.46f, 1f);

            string[] rows =
            {
                "              ",
                "          ss  ",
                "         rbs  ",
                "        rgbs  ",
                "       ssgb   ",
                "      bbss    ",
                "     bbbB     ",
                "    bbbB      ",
                "   bbbB       ",
                "  ssbB        ",
                "  sss         ",
                " sss          ",
                " ss           ",
                "              "
            };

            return BuildGridIcon(rows, c => c switch
            {
                's' => silverHi,
                'b' => blue,
                'B' => barrel,
                'r' => red,
                'g' => green,
                _ => Color.clear
            });
        }

        private static Texture2D MakeEraserBlockIcon(Color topCol, Color bottomCol)
        {
            Color topShade = new(topCol.r * 0.80f, topCol.g * 0.80f, topCol.b * 0.80f, 1f);
            Color botShade = new(bottomCol.r * 0.78f, bottomCol.g * 0.78f, bottomCol.b * 0.78f, 1f);
            Color band = new(0.94f, 0.94f, 0.96f, 0.95f);

            string[] rows =
            {
                "              ",
                "              ",
                "       tttt   ",
                "      tttttT  ",
                "     tttttTT  ",
                "    wwtttTT   ",
                "   bbbbwwT    ",
                "  bbbbbbB     ",
                "  bbbbbBB     ",
                "   BBBB       ",
                "              ",
                "              ",
                "              ",
                "              "
            };

            return BuildGridIcon(rows, c => c switch
            {
                't' => topCol,
                'T' => topShade,
                'w' => band,
                'b' => bottomCol,
                'B' => botShade,
                _ => Color.clear
            });
        }

        private static Texture2D MakeSewNeedleIcon()
        {
            Color steel = new(0.86f, 0.89f, 0.93f, 1f);
            Color thread = new(0.90f, 0.80f, 0.58f, 0.95f);

            string[] rows =
            {
                "              ",
                "         ttt  ",
                "        t nn  ",
                "        tn n  ",
                "       t nn   ",
                "      nn      ",
                "     nn       ",
                "    nn  ttt   ",
                "   nn  t   t  ",
                "  nn    ttt   ",
                " nn           ",
                " n            ",
                "              ",
                "              "
            };

            return BuildGridIcon(rows, c => c == 'n' ? steel : thread);
        }

        private static Texture2D MakeTearPageIcon()
        {
            Color sheet = new(0.94f, 0.92f, 0.87f, 1f);
            Color fold = new(0.75f, 0.71f, 0.64f, 1f);
            Color line = new(0.58f, 0.36f, 0.36f, 0.90f);

            string[] rows =
            {
                "              ",
                "  #######     ",
                "  #######f    ",
                "  #######ff   ",
                "  #######fff  ",
                "  ##llll####  ",
                "  ##########  ",
                "  ##llllll##  ",
                "  ##########  ",
                "  ##lllll###  ",
                "  ##########  ",
                "  ## ## ## #  ",
                "              ",
                "              "
            };

            return BuildGridIcon(rows, c => c switch
            {
                '#' => sheet,
                'f' => fold,
                'l' => line,
                _ => Color.clear
            });
        }

        private static Texture2D MakePageLayoutIcon(bool twoPages)
        {
            Color page = new(0.90f, 0.91f, 0.93f, 1f);
            Color seam = new(0.52f, 0.58f, 0.64f, 1f);

            string[] rows = twoPages
                ? new[]
                {
                    "              ",
                    "              ",
                    " #####s#####  ",
                    " #   #s#   #  ",
                    " #   #s#   #  ",
                    " #   #s#   #  ",
                    " #   #s#   #  ",
                    " #   #s#   #  ",
                    " #   #s#   #  ",
                    " #   #s#   #  ",
                    " #####s#####  ",
                    "              ",
                    "              ",
                    "              "
                }
                : new[]
                {
                    "              ",
                    "   ########   ",
                    "   #      #   ",
                    "   # ssss #   ",
                    "   #      #   ",
                    "   # ssss #   ",
                    "   #      #   ",
                    "   # ssss #   ",
                    "   #      #   ",
                    "   #      #   ",
                    "   ########   ",
                    "              ",
                    "              ",
                    "              "
                };

            return BuildGridIcon(rows, c => c == '#' ? page : seam);
        }

        private static Texture2D MakeSearchMagnifierIcon()
        {
            Color rim = new(0.92f, 0.94f, 0.96f, 1f);
            Color glass = new(0.62f, 0.78f, 0.92f, 0.32f);
            Color glint = new(0.98f, 0.99f, 1.00f, 0.95f);
            Color handle = new(0.84f, 0.70f, 0.46f, 1f);

            string[] rows =
            {
                "              ",
                "   #####      ",
                "  ##ggg##     ",
                " ##gllgg##    ",
                " ##glggg##    ",
                " ##ggggg##    ",
                "  ##ggg##     ",
                "   #####h     ",
                "        hh    ",
                "         hhh  ",
                "          hhh ",
                "           hh ",
                "              ",
                "              "
            };

            return BuildGridIcon(rows, c => c switch
            {
                '#' => rim,
                'g' => glass,
                'l' => glint,
                'h' => handle,
                _ => Color.clear
            });
        }

        private static Texture2D MakeDayStampIcon()
        {
            Color ring = new(0.86f, 0.72f, 0.46f, 1f);
            Color header = new(0.78f, 0.27f, 0.26f, 1f);
            Color sheet = new(0.93f, 0.92f, 0.87f, 1f);
            Color ink = new(0.24f, 0.29f, 0.35f, 0.95f);

            string[] rows =
            {
                "              ",
                "    r    r    ",
                "  ##r####r##  ",
                "  ##########  ",
                "  ssssssssss  ",
                "  s ii  ii s  ",
                "  s        s  ",
                "  s ii  ii s  ",
                "  s        s  ",
                "  s ii  ii s  ",
                "  ssssssssss  ",
                "              ",
                "              ",
                "              "
            };

            return BuildGridIcon(rows, c => c switch
            {
                'r' => ring,
                '#' => header,
                's' => sheet,
                'i' => ink,
                _ => Color.clear
            });
        }

        private void DisposeThemeTextures()
        {
            DestroyTex(ref _leatherGrainTileTex);
            DestroyTex(ref _leatherSpineLeftTex);
            DestroyTex(ref _leatherEdgeShadeTopTex);
            DestroyTex(ref _leatherEdgeShadeBottomTex);
            DestroyTex(ref _leatherEdgeShadeLeftTex);
            DestroyTex(ref _leatherEdgeShadeRightTex);
            DestroyTex(ref _stitchDashHorizTex);
            DestroyTex(ref _stitchDashVertTex);
            _cachedStitchHorizWidth = 0;
            _cachedStitchVertHeight = 0;
            DestroyTex(ref _stitchGrooveTex);
            DestroyTex(ref _leatherRimSheenTex);
            DestroyTex(ref _pageStackEdgeRightTex);
            DestroyTex(ref _pageStackEdgeLeftTex);
            DestroyTex(ref _pageStackEdgeBottomTex);
            DestroyTex(ref _ribbonBookmarkTex);
            DestroyTex(ref _ribbonShadowTex);

            DestroyTex(ref _panelFrameTex);
            DestroyTex(ref _toolbarDividerTex);
            _panelBoxStyle = null;
            _btnIconStyle = null;
            _btnActiveIconStyle = null;
            _btnDangerIconStyle = null;
            _btnDangerConfirmIconStyle = null;
            _btnInkBlackIconStyle = null;
            _btnInkBlueIconStyle = null;
            _btnInkRedIconStyle = null;
            _btnInkGreenIconStyle = null;
            DestroyTex(ref _btnNormalHoverTex);
            DestroyTex(ref _btnActiveHoverTex);
            DestroyTex(ref _btnDangerHoverTex);
            DestroyTex(ref _btnDangerConfirmHoverTex);
            DestroyTex(ref _btnInkBlackHoverTex);
            DestroyTex(ref _btnInkBlueHoverTex);
            DestroyTex(ref _btnInkRedHoverTex);
            DestroyTex(ref _btnInkGreenHoverTex);

            DestroyTex(ref _iconModeTextTex);
            DestroyTex(ref _iconModeDrawTex);
            DestroyTex(ref _iconModeStrikeTex);
            DestroyTex(ref _iconModeEraseTex);
            DestroyTex(ref _iconWoodPencilTex);
            DestroyTex(ref _iconPencilEraserTex);
            DestroyTex(ref _iconPenBlueTex);
            DestroyTex(ref _iconPenRedTex);
            DestroyTex(ref _iconPenBlackTex);
            DestroyTex(ref _iconPenGreenTex);
            DestroyTex(ref _iconPenMultiTex);
            DestroyTex(ref _iconDualEraserTex);
            DestroyTex(ref _iconSandEraserTex);
            DestroyTex(ref _iconSewNeedleTex);
            DestroyTex(ref _iconTearPageTex);
            DestroyTex(ref _iconSinglePageTex);
            DestroyTex(ref _iconSpreadPagesTex);
            DestroyTex(ref _iconSearchTex);
            DestroyTex(ref _iconDayStampTex);
        }
    }
}
