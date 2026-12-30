using System;
using System.Globalization;
using UnityEngine;

namespace Underlord.UI
{
    /// <summary>
    /// 8 genuine, animated, mouse-driven Among Us-style crafting tasks (no Spacebar mashing):
    ///   1. packs   : Drag 5 illustrated foil cards into the open booster pack, then drag the
    ///                glowing Heat-Sealer Iron across the top seam left-to-right with sparks &amp; crimp teeth.
    ///   2. bourbon : Hold &amp; tilt the copper pitcher to pour animated amber whiskey with rising
    ///                foam &amp; bubbles up to the gold neck line, then drag the wooden cork into the neck.
    ///   3. herb    : Click/swipe trimming shears over 6 swaying yellow-green sugar leaves around
    ///                the central emerald bud — snipped leaves visibly drop away with leaf particles.
    ///   4. pods    : Drag the glass syringe plunger downward to inject glowing cyan/magenta
    ///                e-liquid to the coil line, then drag the black mouthpiece cap down until it snaps.
    ///   5. parts   : Click &amp; hold the wrench on 4 rusted hex bolts around the steel turbo hub to
    ///                visibly rotate/unscrew them with flying orange sparks until all 4 pop off.
    ///   6. caps    : Drag the mist spray bottle across the substrate tray to raise humidity to 100%
    ///                and sprout 5 glowing mushrooms, then click/drag each cap into the curing jar.
    ///   7. elixir  : Drag the Bunsen burner heat dial slider to keep the bubbling blue flask
    ///                temperature inside the condensation sweet-spot until distillation hits 100%.
    ///   8. blocks  : Drag 3 scoops of white powder into the steel mold, then drag the hydraulic
    ///                press handle downward to crush it into a dense stamped brick.
    /// </summary>
    internal sealed class ItemThemedMinigames
    {
        private struct Particle
        {
            public bool active;
            public float x;
            public float y;
            public float vx;
            public float vy;
            public float gravity;
            public float life;
            public float maxLife;
            public float size;
            public Color color;
        }

        private const int MaxParticles = 64;
        private readonly Particle[] _particles = new Particle[MaxParticles];

        private string _productId = "bourbon";
        private bool _completed;
        private float _score01 = 1f;
        private string _rating = "PERFECT CRAFT";
        private float _animTime;
        private int _subStep;
        private float _mistakes;

        // 1. Packs: 5 cards -> animated slide-in -> drag heat-sealer iron L->R
        private readonly bool[] _cardStashed = new bool[5];
        private readonly float[] _cardSlide01 = new float[5];
        private int _draggingCard = -1;
        private Vector2 _dragOffset;
        private float _seal01;
        private bool _draggingIron;
        private float _sparkCooldown;
        private static readonly string[] CardNames = { "FIRE\nDRAGON", "HOLO\nCROWN", "CYBER\nKNIGHT", "SHADOW\nWOLF", "GOLD\nACE" };
        private static readonly Color[] CardColors =
        {
            new Color(0.86f, 0.26f, 0.18f, 1f),
            new Color(0.95f, 0.76f, 0.22f, 1f),
            new Color(0.18f, 0.78f, 0.94f, 1f),
            new Color(0.56f, 0.28f, 0.88f, 1f),
            new Color(0.92f, 0.62f, 0.16f, 1f)
        };

        // 2. Bourbon: hold & tilt copper pitcher -> drag wooden cork down
        private float _pour01;
        private float _pitcherTilt01;
        private bool _holdingPitcher;
        private bool _pourStarted;
        private float _cork01;
        private bool _draggingCork;

        // 3. Herb: 6 swaying sugar leaves, snip & fall with shears
        private readonly bool[] _leafSnipped = new bool[6];
        private readonly float[] _leafFallY = new float[6];
        private readonly float[] _leafFallVy = new float[6];
        private readonly float[] _leafFade = new float[6];
        private bool _shearsSwiping;
        private float _shearsSnapAnim;

        // 4. Pods: drag glass syringe plunger down -> drag black mouthpiece cap down
        private float _plunger01;
        private bool _draggingPlunger;
        private bool _plungerMoved;
        private float _cap01;
        private bool _draggingCap;

        // 5. Parts: hold wrench on 4 rusted hex bolts -> rotate with sparks -> pop off
        private readonly float[] _boltProgress = new float[4];
        private readonly bool[] _boltPopped = new bool[4];
        private readonly float[] _boltPopX = new float[4];
        private readonly float[] _boltPopY = new float[4];
        private readonly float[] _boltPopVx = new float[4];
        private readonly float[] _boltPopVy = new float[4];
        private int _activeBolt = -1;
        private float _boltSparkTimer;

        // 6. Caps: drag mist spray bottle across tray -> 5 sprouting mushrooms -> drag/click into curing jar
        private float _humidity01;
        private float _bottleX01 = 0.22f;
        private bool _draggingBottle;
        private float _lastBottleX;
        private float _mistTimer;
        private readonly bool[] _capJarred = new bool[5];
        private int _draggingCapIdx = -1;

        // 7. Elixir: drag Bunsen heat dial slider -> keep bubbling flask in sweet spot
        private float _dial01 = 0.25f;
        private bool _draggingDial;
        private float _temp01 = 0.22f;
        private float _distill01;
        private float _dripPhase;

        // 8. Blocks: drag 3 powder scoops into steel mold -> drag hydraulic press handle down
        private int _scoops;
        private bool _draggingScoop;
        private Vector2 _scoopPos;
        private float _press01;
        private bool _draggingPressHandle;

        // Hover tooltip state (reset each Draw pass)
        private string _hoverPillText;
        private Color _hoverPillAccent = new Color(1f, 0.88f, 0.36f, 1f);
        private GUIStyle _pillLabelStyle;

        public bool IsCompleted { get { return _completed; } }
        public float Score01 { get { return _score01; } }
        public string Rating { get { return _rating; } }

        public void Begin(string productId)
        {
            _productId = Normalize(productId);
            _completed = false;
            _score01 = 1f;
            _rating = "PERFECT CRAFT";
            _animTime = 0f;
            _subStep = 0;
            _mistakes = 0f;

            for (int i = 0; i < MaxParticles; i++) _particles[i].active = false;

            for (int i = 0; i < 5; i++) { _cardStashed[i] = false; _cardSlide01[i] = 0f; }
            _draggingCard = -1;
            _seal01 = 0f;
            _draggingIron = false;
            _sparkCooldown = 0f;

            _pour01 = 0f;
            _pitcherTilt01 = 0f;
            _holdingPitcher = false;
            _pourStarted = false;
            _cork01 = 0f;
            _draggingCork = false;

            for (int i = 0; i < 6; i++)
            {
                _leafSnipped[i] = false;
                _leafFallY[i] = 0f;
                _leafFallVy[i] = 0f;
                _leafFade[i] = 1f;
            }
            _shearsSwiping = false;
            _shearsSnapAnim = 0f;

            _plunger01 = 0f;
            _draggingPlunger = false;
            _plungerMoved = false;
            _cap01 = 0f;
            _draggingCap = false;

            for (int i = 0; i < 4; i++)
            {
                _boltProgress[i] = 0f;
                _boltPopped[i] = false;
                _boltPopX[i] = 0f;
                _boltPopY[i] = 0f;
                _boltPopVx[i] = 0f;
                _boltPopVy[i] = 0f;
            }
            _activeBolt = -1;
            _boltSparkTimer = 0f;

            _humidity01 = 0f;
            _bottleX01 = 0.22f;
            _draggingBottle = false;
            _lastBottleX = 0.22f;
            _mistTimer = 0f;
            for (int i = 0; i < 5; i++) _capJarred[i] = false;
            _draggingCapIdx = -1;

            _dial01 = 0.24f;
            _draggingDial = false;
            _temp01 = 0.22f;
            _distill01 = 0f;
            _dripPhase = 0f;

            _scoops = 0;
            _draggingScoop = false;
            _press01 = 0f;
            _draggingPressHandle = false;
        }

        public void Tick(float udt)
        {
            if (_completed) return;
            _animTime += udt;

            TickParticles(udt);

            bool mouseHeld = Input.GetMouseButton(0);

            // 1. Packs slide-in animation
            if (_productId == "packs")
            {
                int allSlid = 0;
                for (int i = 0; i < 5; i++)
                {
                    if (_cardStashed[i])
                    {
                        _cardSlide01[i] = Mathf.Min(1f, _cardSlide01[i] + udt * 4.5f);
                        if (_cardSlide01[i] >= 0.99f) allSlid++;
                    }
                }
                if (_subStep == 0 && allSlid >= 5) _subStep = 1;
                if (_sparkCooldown > 0f) _sparkCooldown -= udt;
            }

            // 2. Bourbon pitcher tilt & pour physics
            if (_productId == "bourbon" && _subStep == 0)
            {
                if (!mouseHeld) _holdingPitcher = false;
                float targetTilt = _holdingPitcher ? 1f : 0f;
                _pitcherTilt01 = Mathf.MoveTowards(_pitcherTilt01, targetTilt, udt * 5.5f);

                if (_holdingPitcher && _pitcherTilt01 > 0.35f)
                {
                    _pourStarted = true;
                    _pour01 = Mathf.Min(1f, _pour01 + 0.42f * udt);
                    if (_pour01 >= 1f) FinishBourbonPour();
                }
                else if (!_holdingPitcher && _pourStarted && _pour01 >= 0.20f)
                {
                    FinishBourbonPour();
                }
            }

            // 3. Herb falling snipped leaves & shears snap animation
            if (_productId == "herb")
            {
                if (_shearsSnapAnim > 0f) _shearsSnapAnim = Mathf.Max(0f, _shearsSnapAnim - udt * 6f);
                if (!mouseHeld) _shearsSwiping = false;
                for (int i = 0; i < 6; i++)
                {
                    if (_leafSnipped[i] && _leafFade[i] > 0f)
                    {
                        _leafFallVy[i] += 360f * udt;
                        _leafFallY[i] += _leafFallVy[i] * udt;
                        _leafFade[i] = Mathf.Max(0f, _leafFade[i] - udt * 1.15f);
                    }
                }
            }

            // 5. Parts wrench unscrewing & popped bolt physics
            if (_productId == "parts")
            {
                if (!mouseHeld) _activeBolt = -1;
                if (_activeBolt >= 0 && _activeBolt < 4 && !_boltPopped[_activeBolt])
                {
                    _boltProgress[_activeBolt] += udt * 1.45f;
                    _boltSparkTimer -= udt;
                    if (_boltProgress[_activeBolt] >= 1f)
                    {
                        _boltProgress[_activeBolt] = 1f;
                        _boltPopped[_activeBolt] = true;
                        int bi = _activeBolt;
                        _boltPopVx[bi] = (bi % 2 == 0 ? -1f : 1f) * UnityEngine.Random.Range(95f, 150f);
                        _boltPopVy[bi] = -UnityEngine.Random.Range(110f, 175f);
                        _activeBolt = -1;

                        int popped = 0;
                        for (int k = 0; k < 4; k++) if (_boltPopped[k]) popped++;
                        if (popped >= 4) Complete(1.0f, "CLEAN STRIP");
                    }
                }
                for (int i = 0; i < 4; i++)
                {
                    if (_boltPopped[i])
                    {
                        _boltPopVy[i] += 460f * udt;
                        _boltPopX[i] += _boltPopVx[i] * udt;
                        _boltPopY[i] += _boltPopVy[i] * udt;
                    }
                }
            }

            // 6. Caps mist cooldown
            if (_productId == "caps")
            {
                if (_mistTimer > 0f) _mistTimer -= udt;
            }

            // 7. Elixir thermal simulation driven by Bunsen heat dial slider
            if (_productId == "elixir")
            {
                float drift = Mathf.Sin(_animTime * 1.9f) * 0.055f + Mathf.Cos(_animTime * 0.85f) * 0.035f;
                float targetTemp = Mathf.Clamp01(_dial01 * 1.04f + drift);
                _temp01 = Mathf.MoveTowards(_temp01, targetTemp, udt * 0.55f);

                if (_temp01 >= 0.46f && _temp01 <= 0.76f)
                {
                    _distill01 = Mathf.Min(1f, _distill01 + 0.30f * udt);
                    _dripPhase += udt * 2.8f;
                    if (_distill01 >= 1f)
                    {
                        Complete(Mathf.Clamp01(1f - _mistakes * 0.14f), _mistakes < 0.3f ? "PURE CONDENSATION" : "DISTILLED BATCH");
                    }
                }
                else if (_temp01 > 0.86f)
                {
                    _mistakes += udt * 0.55f;
                }
            }

            if (!mouseHeld)
            {
                _draggingCard = -1;
                _draggingIron = false;
                _draggingCork = false;
                _draggingPlunger = false;
                _draggingCap = false;
                _draggingBottle = false;
                _draggingCapIdx = -1;
                _draggingDial = false;
                _draggingScoop = false;
                _draggingPressHandle = false;
            }
        }

        public void Draw(Rect area, Texture2D whiteTex, Texture2D circleTex, GUIStyle titleStyle, GUIStyle bodyStyle, GUIStyle centerBold, GUIStyle smallStyle)
        {
            _hoverPillText = null;
            _hoverPillAccent = new Color(1f, 0.88f, 0.36f, 1f);

            switch (_productId)
            {
                case "packs": DrawPacks(area, whiteTex, circleTex, titleStyle, bodyStyle, centerBold, smallStyle); break;
                case "bourbon": DrawBourbon(area, whiteTex, circleTex, titleStyle, bodyStyle, centerBold, smallStyle); break;
                case "herb": DrawHerb(area, whiteTex, circleTex, titleStyle, bodyStyle, centerBold, smallStyle); break;
                case "pods": DrawPods(area, whiteTex, circleTex, titleStyle, bodyStyle, centerBold, smallStyle); break;
                case "parts": DrawParts(area, whiteTex, circleTex, titleStyle, bodyStyle, centerBold, smallStyle); break;
                case "caps": DrawCaps(area, whiteTex, circleTex, titleStyle, bodyStyle, centerBold, smallStyle); break;
                case "elixir": DrawElixir(area, whiteTex, circleTex, titleStyle, bodyStyle, centerBold, smallStyle); break;
                case "blocks": DrawBlocks(area, whiteTex, circleTex, titleStyle, bodyStyle, centerBold, smallStyle); break;
                default: DrawBourbon(area, whiteTex, circleTex, titleStyle, bodyStyle, centerBold, smallStyle); break;
            }

            DrawParticles(whiteTex, circleTex);
            DrawHoverTooltipPill(whiteTex, smallStyle);
        }

        private void SetHoverPill(string text, Color accent)
        {
            _hoverPillText = text;
            _hoverPillAccent = accent;
        }

        private void DrawHoverTooltipPill(Texture2D tex, GUIStyle fallbackStyle)
        {
            if (string.IsNullOrEmpty(_hoverPillText) || Event.current == null) return;
            if (_pillLabelStyle == null)
            {
                _pillLabelStyle = new GUIStyle(fallbackStyle != null ? fallbackStyle : GUI.skin.label)
                {
                    fontSize = 12,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = false
                };
                _pillLabelStyle.normal.textColor = new Color(1f, 0.98f, 0.92f, 1f);
            }

            GUIContent content = new GUIContent(_hoverPillText);
            Vector2 sz = _pillLabelStyle.CalcSize(content);
            float w = Mathf.Max(84f, sz.x + 22f);
            float h = 26f;

            Vector2 mp = Event.current.mousePosition;
            float px = mp.x + 16f;
            float py = mp.y - 24f;
            if (px + w > Screen.width - 8f) px = mp.x - w - 12f;
            if (py < 8f) py = mp.y + 18f;
            if (py + h > Screen.height - 8f) py = Screen.height - h - 8f;

            Rect pill = new Rect(px, py, w, h);
            // Crisp dark outer outline + dark fill + glowing accent rim
            Box(tex, new Rect(pill.x - 2f, pill.y - 2f, pill.width + 4f, pill.height + 4f), new Color(0.02f, 0.02f, 0.03f, 0.94f));
            Box(tex, pill, new Color(0.07f, 0.08f, 0.11f, 0.96f));
            Outline(tex, pill, _hoverPillAccent, 2f);
            GUI.Label(pill, content, _pillLabelStyle);
        }

        // ================================================================== 1. PACKS
        // Drag 5 illustrated foil cards into open booster pack -> drag Heat-Sealer Iron across top seam L->R
        private void DrawPacks(Rect area, Texture2D tex, Texture2D circ, GUIStyle title, GUIStyle body, GUIStyle centerBold, GUIStyle small)
        {
            int stashedCount = 0;
            for (int i = 0; i < 5; i++) if (_cardStashed[i]) stashedCount++;

            GUI.Label(new Rect(area.x, area.y + 2f, area.width, 28f), "PACK BUNDLES · STUFF FOIL PACK & HEAT-SEAL", title);
            string instr = _subStep == 0
                ? "Step 1: Drag all 5 collectible cards into the open metallic booster pack (" + stashedCount + " / 5)"
                : "Step 2: Drag the glowing Heat-Sealer Iron left-to-right across the top seam! (" + Mathf.RoundToInt(_seal01 * 100f) + "%)";
            GUI.Label(new Rect(area.x, area.y + 30f, area.width, 22f), instr, body);

            Rect stage = new Rect(area.x, area.y + 56f, area.width, area.height - 60f);
            VGrad(tex, stage, new Color(0.06f, 0.08f, 0.13f, 1f), new Color(0.04f, 0.05f, 0.08f, 1f), 8);
            Outline(tex, stage, new Color(0.28f, 0.88f, 0.96f, 0.45f), 2f);

            Event e = Event.current;
            Vector2 mp = e != null ? e.mousePosition : Vector2.zero;

            // Right side: Open Metallic Foil Booster Pack
            Rect packRect = new Rect(stage.xMax - 270f, stage.y + 62f, 224f, 276f);
            Rect dropZone = new Rect(packRect.x - 24f, packRect.y - 36f, packRect.width + 48f, packRect.height + 52f);
            bool hoverPack = _draggingCard >= 0 && dropZone.Contains(mp);

            // Outer metallic shimmer border
            Color borderCol = hoverPack
                ? new Color(0.32f, 1f, 0.56f, 1f)
                : (_subStep == 1 ? new Color(1f, 0.62f, 0.20f, 0.95f) : new Color(0.84f, 0.72f, 0.34f, 0.92f));
            Box(tex, new Rect(packRect.x - 3f, packRect.y - 3f, packRect.width + 6f, packRect.height + 6f), borderCol);

            // Open inner slot pocket at top of pack
            Rect innerSlot = new Rect(packRect.x + 12f, packRect.y + 18f, packRect.width - 24f, 44f);
            VGrad(tex, packRect, new Color(0.18f, 0.22f, 0.32f, 1f), new Color(0.09f, 0.12f, 0.18f, 1f), 10);
            Box(tex, innerSlot, new Color(0.03f, 0.04f, 0.07f, 0.98f));
            Outline(tex, innerSlot, hoverPack ? new Color(0.35f, 1f, 0.58f, 1f) : new Color(0.45f, 0.52f, 0.66f, 0.7f), 1.5f);

            // Cards sliding down into the inner slot!
            for (int i = 0; i < 5; i++)
            {
                if (!_cardStashed[i]) continue;
                float slide = _cardSlide01[i];
                float cardY = Mathf.Lerp(packRect.y - 38f, packRect.y + 30f + i * 3f, slide);
                float visH = Mathf.Lerp(95f, 34f, slide);
                Rect sc = new Rect(packRect.x + 26f + i * 4f, cardY, packRect.width - 68f, visH);
                Box(tex, sc, CardColors[i]);
                Outline(tex, sc, new Color(1f, 0.95f, 0.72f, 0.85f), 1f);
            }

            // Front foil flap covering lower pack body
            Rect frontFlap = new Rect(packRect.x, packRect.y + 56f, packRect.width, packRect.height - 56f);
            VGrad(tex, frontFlap, new Color(0.22f, 0.28f, 0.40f, 0.98f), new Color(0.12f, 0.16f, 0.24f, 0.98f), 10);
            // Animated holographic sheen sweeping across pack front
            float packShimY = frontFlap.y + ((_animTime * 68f) % (frontFlap.height - 18f));
            Box(tex, new Rect(frontFlap.x, packShimY, frontFlap.width, 16f), new Color(0.35f, 0.95f, 1f, 0.16f));

            // Center collector emblem on pack front
            float pcx = frontFlap.x + frontFlap.width * 0.5f;
            float pcy = frontFlap.y + frontFlap.height * 0.48f;
            Circle(circ, pcx, pcy, 44f, new Color(0.07f, 0.09f, 0.14f, 0.90f));
            Circle(circ, pcx, pcy, 34f, new Color(0.96f, 0.78f, 0.26f, 0.92f));
            Circle(circ, pcx, pcy, 22f, new Color(0.20f, 0.88f, 0.98f, 0.90f));
            GUI.Label(new Rect(frontFlap.x, pcy - 12f, frontFlap.width, 24f), "HOLO", centerBold);

            // Bottom foil crimp teeth
            for (float rx = packRect.x + 4f; rx < packRect.xMax - 5f; rx += 8f)
                Box(tex, new Rect(rx, packRect.yMax - 12f, 4f, 12f), new Color(0.10f, 0.12f, 0.16f, 0.75f));

            // Top seam crimp teeth behind the heat-sealer iron
            Rect topSeam = new Rect(packRect.x, packRect.y, packRect.width, 18f);
            Box(tex, topSeam, _subStep == 1 ? new Color(0.30f, 0.34f, 0.42f, 0.98f) : new Color(0.24f, 0.28f, 0.36f, 0.90f));
            if (_seal01 > 0.01f)
            {
                float sealedW = topSeam.width * _seal01;
                Box(tex, new Rect(topSeam.x, topSeam.y, sealedW, topSeam.height), new Color(0.98f, 0.72f, 0.22f, 0.95f));
                for (float rx = topSeam.x + 3f; rx < topSeam.x + sealedW - 3f; rx += 7f)
                    Box(tex, new Rect(rx, topSeam.y + 2f, 3.5f, topSeam.height - 4f), new Color(0.45f, 0.24f, 0.06f, 0.75f));
            }

            // Card-stack counter pill
            Rect counterRect = new Rect(packRect.x + 22f, packRect.yMax - 46f, packRect.width - 44f, 26f);
            Box(tex, counterRect, new Color(0.06f, 0.07f, 0.10f, 0.92f));
            GUI.Label(counterRect, "CARDS: " + stashedCount + " / 5", centerBold);

            if (hoverPack)
            {
                GUI.Label(new Rect(packRect.x, packRect.y - 26f, packRect.width, 22f), "▼ DROP INTO PACK ▼", centerBold);
            }

            // Left side: 5 illustrated collectible cards (drawn before dragged card so dragged is on top)
            for (int i = 0; i < 5; i++)
            {
                if (_cardStashed[i] || _draggingCard == i) continue;
                Rect baseCard = PackCardRect(stage, i);
                bool hovered = _subStep == 0 && _draggingCard < 0 && baseCard.Contains(mp);
                Rect drawRect = hovered ? new Rect(baseCard.x, baseCard.y - 6f, baseCard.width, baseCard.height) : baseCard;
                if (hovered)
                {
                    SetHoverPill("DRAG INTO BAG →", new Color(1f, 0.88f, 0.36f, 1f));
                }
                DrawCollectibleCard(tex, circ, drawRect, i, hovered, centerBold);

                if (_subStep == 0 && e != null && e.type == EventType.MouseDown && e.button == 0 && (drawRect.Contains(mp) || baseCard.Contains(mp)))
                {
                    _draggingCard = i;
                    _dragOffset = mp - new Vector2(drawRect.x, drawRect.y);
                    e.Use();
                }
            }

            // Draw actively dragged card on top
            if (_draggingCard >= 0)
            {
                Rect dragRect = new Rect(mp.x - _dragOffset.x, mp.y - _dragOffset.y, 126f, 152f);
                Box(tex, new Rect(dragRect.x + 6f, dragRect.y + 8f, dragRect.width, dragRect.height), new Color(0f, 0f, 0f, 0.45f));
                DrawCollectibleCard(tex, circ, dragRect, _draggingCard, true, centerBold);

                if (e != null && e.type == EventType.MouseUp && e.button == 0)
                {
                    if (dropZone.Contains(mp) || dropZone.Overlaps(dragRect))
                    {
                        _cardStashed[_draggingCard] = true;
                        _cardSlide01[_draggingCard] = 0f;
                        SpawnBurst(packRect.x + packRect.width * 0.5f, packRect.y + 24f, 8, CardColors[_draggingCard], 90f, 140f);
                    }
                    _draggingCard = -1;
                    e.Use();
                }
            }

            // Step 2: Glowing Heat-Sealer Iron on left lip of pack — drag left-to-right!
            if (_subStep == 1)
            {
                // Left helper instruction banner
                Rect hintBox = new Rect(stage.x + 36f, stage.y + 135f, stage.width - 350f, 96f);
                Box(tex, hintBox, new Color(0.12f, 0.09f, 0.07f, 0.92f));
                Outline(tex, hintBox, new Color(1f, 0.56f, 0.16f, 0.90f), 2f);
                GUI.Label(new Rect(hintBox.x + 12f, hintBox.y + 16f, hintBox.width - 24f, 28f), "ALL 5 CARDS PACKED!", centerBold);
                GUI.Label(new Rect(hintBox.x + 12f, hintBox.y + 48f, hintBox.width - 24f, 36f),
                    "Grab the glowing orange Heat-Sealer Iron on the pack lip and drag it left → right to zip-seal!", small);

                float ironX = Mathf.Lerp(topSeam.x - 16f, topSeam.xMax - 12f, _seal01);
                float ironY = topSeam.y - 34f;
                Rect ironHit = new Rect(ironX - 18f, ironY - 12f, 70f, 78f);
                bool hoverIron = ironHit.Contains(mp);
                if (hoverIron && !_draggingIron)
                {
                    SetHoverPill("DRAG RIGHT TO SEAL →", new Color(1f, 0.56f, 0.14f, 1f));
                }

                // Guide arrow across top seam
                if (_seal01 < 0.85f)
                {
                    float pulse = 0.65f + 0.35f * Mathf.Sin(_animTime * 9f);
                    GUI.color = new Color(1f, 0.72f, 0.24f, pulse);
                    GUI.Label(new Rect(topSeam.x + 20f, topSeam.y - 26f, topSeam.width - 20f, 22f), "DRAG IRON  →  →  →", centerBold);
                    GUI.color = Color.white;
                }

                // Bright orange hover halo around heat-sealer iron
                if (hoverIron || _draggingIron)
                {
                    Rect ironGlow = new Rect(ironX - 7f, ironY - 15f, 46f, 64f);
                    Box(tex, ironGlow, new Color(1f, 0.52f, 0.10f, 0.24f));
                    Outline(tex, ironGlow, new Color(1f, 0.68f, 0.18f, 1f), 2f);
                }

                // Heat-Sealer Iron graphic (insulated grip + steel body + glowing hot tip)
                Box(tex, new Rect(ironX + 2f, ironY - 10f, 28f, 24f), hoverIron || _draggingIron ? new Color(0.34f, 0.28f, 0.24f, 1f) : new Color(0.20f, 0.22f, 0.26f, 1f));
                Box(tex, new Rect(ironX - 2f, ironY + 12f, 36f, 18f), hoverIron || _draggingIron ? new Color(0.96f, 0.78f, 0.56f, 1f) : new Color(0.68f, 0.72f, 0.78f, 1f));
                float glow = 0.80f + 0.20f * Mathf.Sin(_animTime * 18f);
                Box(tex, new Rect(ironX, ironY + 30f, 32f, 14f), new Color(1f, hoverIron ? 0.54f : 0.42f, 0.10f, glow));
                Circle(circ, ironX + 16f, ironY + 42f, (_draggingIron || hoverIron) ? 14f : 7f, new Color(1f, 0.78f, 0.24f, hoverIron ? 0.85f : 0.65f));

                if (e != null)
                {
                    if (e.type == EventType.MouseDown && e.button == 0 && ironHit.Contains(mp))
                    {
                        _draggingIron = true;
                        e.Use();
                    }
                    else if (_draggingIron && (e.type == EventType.MouseDrag || e.type == EventType.MouseMove))
                    {
                        float nextSeal = Mathf.Clamp01((mp.x - topSeam.x) / topSeam.width);
                        if (nextSeal > _seal01)
                        {
                            _seal01 = nextSeal;
                            if (_sparkCooldown <= 0f)
                            {
                                _sparkCooldown = 0.03f;
                                SpawnBurst(topSeam.x + topSeam.width * _seal01, topSeam.y + 8f, 3, new Color(1f, 0.68f, 0.18f, 1f), 110f, 240f);
                            }
                            if (_seal01 >= 0.96f)
                            {
                                SpawnBurst(topSeam.xMax, topSeam.y + 8f, 14, new Color(1f, 0.82f, 0.28f, 1f), 150f, 260f);
                                Complete(1.0f, "AIRTIGHT HOLO SEAL");
                            }
                        }
                        e.Use();
                    }
                    else if (e.type == EventType.MouseUp && e.button == 0)
                    {
                        _draggingIron = false;
                    }
                }
            }
        }

        private static Rect PackCardRect(Rect stage, int idx)
        {
            int col = idx % 3;
            int row = idx / 3;
            float xOff = row == 1 ? 66f : 0f;
            return new Rect(stage.x + 34f + xOff + col * 144f, stage.y + 34f + row * 168f, 126f, 152f);
        }

        private void DrawCollectibleCard(Texture2D tex, Texture2D circ, Rect r, int idx, bool lifted, GUIStyle centerBold)
        {
            Color col = CardColors[idx];
            if (lifted)
            {
                // Bright glowing gold/white hover rim
                Box(tex, new Rect(r.x - 5f, r.y - 5f, r.width + 10f, r.height + 10f), new Color(1f, 0.86f, 0.34f, 0.42f));
                Box(tex, new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), Color.white);
            }
            else
            {
                Box(tex, new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), new Color(1f, 0.90f, 0.56f, 0.90f));
            }
            VGrad(tex, r, col, new Color(col.r * 0.45f, col.g * 0.45f, col.b * 0.50f, 1f), 6);

            // Inner artwork window
            Rect art = new Rect(r.x + 9f, r.y + 10f, r.width - 18f, 74f);
            Box(tex, art, new Color(0.08f, 0.08f, 0.12f, 0.88f));
            float acx = art.x + art.width * 0.5f;
            float acy = art.y + art.height * 0.5f;

            // Distinct mini-illustration per card
            switch (idx)
            {
                case 0: // Fire Dragon
                    Circle(circ, acx, acy + 4f, 22f, new Color(1f, 0.36f, 0.12f, 0.90f));
                    Circle(circ, acx, acy - 6f, 14f, new Color(1f, 0.78f, 0.22f, 0.95f));
                    Circle(circ, acx, acy - 12f, 7f, new Color(1f, 0.96f, 0.78f, 1f));
                    break;
                case 1: // Holo Crown
                    Box(tex, new Rect(acx - 22f, acy + 2f, 44f, 14f), new Color(1f, 0.82f, 0.22f, 1f));
                    Box(tex, new Rect(acx - 20f, acy - 14f, 10f, 18f), new Color(1f, 0.86f, 0.30f, 1f));
                    Box(tex, new Rect(acx - 5f, acy - 20f, 10f, 24f), new Color(1f, 0.92f, 0.45f, 1f));
                    Box(tex, new Rect(acx + 10f, acy - 14f, 10f, 18f), new Color(1f, 0.86f, 0.30f, 1f));
                    Circle(circ, acx, acy + 8f, 4f, new Color(0.24f, 0.92f, 1f, 1f));
                    break;
                case 2: // Cyber Knight
                    Circle(circ, acx, acy, 21f, new Color(0.24f, 0.32f, 0.44f, 1f));
                    Box(tex, new Rect(acx - 16f, acy - 6f, 32f, 8f), new Color(0.20f, 0.96f, 1f, 1f));
                    Box(tex, new Rect(acx - 4f, acy - 22f, 8f, 12f), new Color(0.20f, 0.88f, 0.98f, 1f));
                    break;
                case 3: // Shadow Wolf
                    Circle(circ, acx, acy + 4f, 19f, new Color(0.36f, 0.20f, 0.56f, 1f));
                    Box(tex, new Rect(acx - 16f, acy - 20f, 9f, 16f), new Color(0.46f, 0.26f, 0.68f, 1f));
                    Box(tex, new Rect(acx + 7f, acy - 20f, 9f, 16f), new Color(0.46f, 0.26f, 0.68f, 1f));
                    Circle(circ, acx - 7f, acy, 3.5f, new Color(0.95f, 0.35f, 1f, 1f));
                    Circle(circ, acx + 7f, acy, 3.5f, new Color(0.95f, 0.35f, 1f, 1f));
                    break;
                default: // Gold Ace
                    Circle(circ, acx, acy, 20f, new Color(1f, 0.78f, 0.20f, 0.95f));
                    Circle(circ, acx, acy, 11f, new Color(0.14f, 0.10f, 0.06f, 0.90f));
                    Circle(circ, acx, acy, 5f, new Color(1f, 0.94f, 0.65f, 1f));
                    break;
            }

            // Animated foil shimmer band across card
            float shimY = r.y + ((_animTime * 80f + idx * 27f) % (r.height - 14f));
            Box(tex, new Rect(r.x + 2f, shimY, r.width - 4f, 10f), new Color(1f, 1f, 1f, lifted ? 0.32f : 0.16f));

            GUI.Label(new Rect(r.x + 4f, r.y + 88f, r.width - 8f, 54f), CardNames[idx], centerBold);
        }

        // ================================================================== 2. BOURBON
        // Hold & tilt copper pitcher to pour amber whiskey with foam & bubbles -> drag wooden cork down
        private void DrawBourbon(Rect area, Texture2D tex, Texture2D circ, GUIStyle title, GUIStyle body, GUIStyle centerBold, GUIStyle small)
        {
            GUI.Label(new Rect(area.x, area.y + 2f, area.width, 28f), "BOURBON · TILT COPPER PITCHER & CORK BOTTLE", title);
            string instr = _subStep == 0
                ? "Step 1: Click & HOLD the Copper Pitcher to tilt & pour amber whiskey up to the gold neck line!"
                : "Step 2: Drag the Wooden Cork straight down into the bottle neck to seal it!";
            GUI.Label(new Rect(area.x, area.y + 30f, area.width, 22f), instr, body);

            Rect stage = new Rect(area.x, area.y + 56f, area.width, area.height - 60f);
            VGrad(tex, stage, new Color(0.11f, 0.07f, 0.04f, 1f), new Color(0.05f, 0.03f, 0.02f, 1f), 8);
            Outline(tex, stage, new Color(0.95f, 0.72f, 0.26f, 0.45f), 2f);

            // Oak bar counter
            float counterY = stage.yMax - 36f;
            Box(tex, new Rect(stage.x, counterY, stage.width, 36f), new Color(0.24f, 0.14f, 0.07f, 1f));
            Box(tex, new Rect(stage.x, counterY, stage.width, 4f), new Color(0.52f, 0.32f, 0.15f, 1f));

            Event e = Event.current;
            Vector2 mp = e != null ? e.mousePosition : Vector2.zero;

            float cx = stage.x + stage.width * 0.52f;

            // Glass Bottle
            float bw = 148f;
            float bh = 186f;
            float bx = cx - bw * 0.5f;
            float by = counterY - bh;
            Rect neck = new Rect(cx - 28f, by - 56f, 56f, 58f);
            Rect bottleInner = new Rect(bx + 8f, by + 8f, bw - 16f, bh - 18f);

            Box(tex, new Rect(bx, by, bw, bh), new Color(0.75f, 0.82f, 0.90f, 0.14f));
            Box(tex, neck, new Color(0.75f, 0.82f, 0.90f, 0.16f));

            // Gold target neck line band (0.68..0.86)
            float zBot = bottleInner.yMax - bottleInner.height * 0.68f;
            float zTop = bottleInner.yMax - bottleInner.height * 0.86f;
            Rect goldBand = new Rect(bx - 8f, zTop, bw + 16f, zBot - zTop);
            Box(tex, goldBand, new Color(0.98f, 0.80f, 0.24f, 0.26f));
            Outline(tex, goldBand, new Color(1f, 0.84f, 0.30f, 0.96f), 2f);
            GUI.Label(new Rect(bx + bw + 18f, zTop + 2f, 170f, 24f), "◄ GOLD NECK LINE", small);

            // Animated Amber Whiskey Liquid + Rising Foam + Bubbles
            float liqH = bottleInner.height * Mathf.Clamp01(_pour01);
            if (liqH > 1f)
            {
                Rect liq = new Rect(bottleInner.x, bottleInner.yMax - liqH, bottleInner.width, liqH);
                Color topC = _pour01 > 0.88f ? new Color(0.94f, 0.28f, 0.18f, 0.94f) : new Color(0.96f, 0.64f, 0.16f, 0.94f);
                Color botC = _pour01 > 0.88f ? new Color(0.56f, 0.10f, 0.08f, 0.96f) : new Color(0.54f, 0.22f, 0.05f, 0.96f);
                VGrad(tex, liq, topC, botC, 10);

                // Foam collar
                Box(tex, new Rect(liq.x, liq.y, liq.width, 6f), new Color(1f, 0.94f, 0.76f, 0.88f));
                for (int b = 0; b < 7; b++)
                {
                    float bubX = liq.x + 12f + b * ((liq.width - 24f) / 6f) + Mathf.Sin(_animTime * 5f + b) * 3f;
                    float bubY = liq.yMax - ((_animTime * 48f + b * 23f) % Mathf.Max(10f, liqH));
                    Circle(circ, bubX, bubY, 3.5f, new Color(1f, 0.92f, 0.68f, 0.62f));
                }
            }

            // Glass rim & specular shine
            Outline(tex, new Rect(bx, by, bw, bh), new Color(0.88f, 0.92f, 0.96f, 0.72f), 3f);
            Outline(tex, neck, new Color(0.88f, 0.92f, 0.96f, 0.72f), 2.5f);
            Box(tex, new Rect(bx + 12f, by + 12f, 7f, bh - 34f), new Color(1f, 1f, 1f, 0.20f));

            // Pouring amber stream from tilted copper pitcher spout
            if (_subStep == 0 && _holdingPitcher && _pitcherTilt01 > 0.35f)
            {
                float streamTop = neck.y - 24f;
                float streamBot = bottleInner.yMax - liqH;
                float wobble = Mathf.Sin(_animTime * 26f) * 2f;
                Box(tex, new Rect(cx - 5f + wobble, streamTop, 10f, Mathf.Max(8f, streamBot - streamTop)), new Color(0.98f, 0.68f, 0.18f, 0.94f));
                Circle(circ, cx + wobble, streamBot, 8f, new Color(1f, 0.90f, 0.56f, 0.80f));
            }

            // Step 1: Interactive Copper Pitcher (hold mouse on pitcher to tilt & pour)
            if (_subStep == 0)
            {
                float pitchX = cx - 220f + _pitcherTilt01 * 48f;
                float pitchY = neck.y - 72f + _pitcherTilt01 * 18f;
                Rect pitcherHit = new Rect(pitchX - 18f, pitchY - 14f, 170f, 134f);
                bool hoverPitcher = pitcherHit.Contains(mp);
                if (hoverPitcher && !_holdingPitcher)
                {
                    SetHoverPill("HOLD TO POUR", new Color(1f, 0.80f, 0.30f, 1f));
                }

                // Pitcher rotated visually via GUIUtility.RotateAroundPivot
                Matrix4x4 prevMat = GUI.matrix;
                Vector2 pivot = new Vector2(pitchX + 110f, pitchY + 46f);
                GUIUtility.RotateAroundPivot(_pitcherTilt01 * 38f, pivot);

                if (hoverPitcher || _holdingPitcher)
                {
                    Rect glowR = new Rect(pitchX + 3f, pitchY + 3f, 110f, 98f);
                    Box(tex, glowR, new Color(1f, 0.82f, 0.32f, 0.25f));
                    Outline(tex, glowR, new Color(1f, 0.88f, 0.42f, 1f), 2.5f);
                }

                // Handle
                Outline(tex, new Rect(pitchX - 16f, pitchY + 20f, 26f, 56f), hoverPitcher ? new Color(1f, 0.72f, 0.34f, 1f) : new Color(0.86f, 0.50f, 0.22f, 1f), 5f);
                // Copper pot body
                HGrad(tex, new Rect(pitchX + 8f, pitchY + 8f, 100f, 88f), new Color(0.54f, 0.24f, 0.10f, 1f), new Color(0.94f, 0.58f, 0.28f, 1f), 10);
                // Spout
                Box(tex, new Rect(pitchX + 102f, pitchY + 14f, 34f, 18f), new Color(0.88f, 0.52f, 0.24f, 1f));
                // Rivet band
                Box(tex, new Rect(pitchX + 8f, pitchY + 48f, 100f, 8f), new Color(0.36f, 0.16f, 0.06f, 1f));
                Outline(tex, new Rect(pitchX + 8f, pitchY + 8f, 100f, 88f), hoverPitcher || _holdingPitcher ? new Color(1f, 0.94f, 0.62f, 1f) : new Color(0.45f, 0.22f, 0.10f, 0.9f), hoverPitcher || _holdingPitcher ? 3f : 2f);
                GUI.Label(new Rect(pitchX + 8f, pitchY + 20f, 100f, 28f), _holdingPitcher ? "POURING!" : "HOLD\nPITCHER", centerBold);

                GUI.matrix = prevMat;

                // Level readout on right
                Rect readBox = new Rect(bx + bw + 18f, by + 72f, 168f, 70f);
                Box(tex, readBox, new Color(0.09f, 0.07f, 0.05f, 0.92f));
                Outline(tex, readBox, new Color(0.90f, 0.62f, 0.24f, 0.80f), 1.5f);
                string lvlText = _pour01 > 0.88f ? "OVERFILLED!" : (_pour01 >= 0.68f ? "GOLD LINE!" : "FILLING...");
                GUI.Label(new Rect(readBox.x, readBox.y + 8f, readBox.width, 24f), lvlText, centerBold);
                GUI.Label(new Rect(readBox.x, readBox.y + 36f, readBox.width, 22f), Mathf.RoundToInt(_pour01 * 100f) + "%  ·  90 PROOF", centerBold);

                if (e != null)
                {
                    if (e.type == EventType.MouseDown && e.button == 0 && pitcherHit.Contains(mp))
                    {
                        _holdingPitcher = true;
                        e.Use();
                    }
                    else if (e.type == EventType.MouseUp && e.button == 0 && _holdingPitcher)
                    {
                        _holdingPitcher = false;
                        e.Use();
                    }
                }
            }
            else
            {
                // Step 2: Drag Wooden Cork down into the bottle neck!
                float corkTopY = neck.y - 76f;
                float corkBotY = neck.y + 6f;
                float corkY = Mathf.Lerp(corkTopY, corkBotY, _cork01);
                Rect corkRect = new Rect(cx - 26f, corkY, 52f, 38f);
                Rect corkHit = new Rect(corkRect.x - 16f, corkRect.y - 12f, corkRect.width + 32f, corkRect.height + 24f);
                bool hoverCork = corkHit.Contains(mp);
                if (hoverCork && !_draggingCork)
                {
                    SetHoverPill("DRAG DOWN TO CORK", new Color(1f, 0.92f, 0.64f, 1f));
                }

                // Downward guide arrow
                float pulse = 0.6f + 0.4f * Mathf.Sin(_animTime * 8f);
                GUI.color = new Color(1f, 0.86f, 0.40f, pulse);
                GUI.Label(new Rect(cx - 110f, corkTopY - 26f, 220f, 24f), "▼ DRAG CORK DOWN ▼", centerBold);
                GUI.color = Color.white;

                if (hoverCork || _draggingCork)
                {
                    Rect corkGlow = new Rect(corkRect.x - 4f, corkRect.y - 4f, corkRect.width + 8f, corkRect.height + 8f);
                    Box(tex, corkGlow, new Color(1f, 0.92f, 0.64f, 0.30f));
                    Outline(tex, corkGlow, new Color(1f, 0.94f, 0.72f, 1f), 2f);
                }

                // Wooden cork with wood grain
                HGrad(tex, corkRect, new Color(0.58f, 0.38f, 0.18f, 1f), new Color(0.84f, 0.62f, 0.34f, 1f), 6);
                Box(tex, new Rect(corkRect.x + 8f, corkRect.y + 6f, 4f, corkRect.height - 12f), new Color(0.45f, 0.28f, 0.12f, 0.6f));
                Box(tex, new Rect(corkRect.x + 28f, corkRect.y + 10f, 3f, corkRect.height - 16f), new Color(0.45f, 0.28f, 0.12f, 0.6f));
                Outline(tex, corkRect, _draggingCork || hoverCork ? new Color(1f, 0.95f, 0.76f, 1f) : new Color(0.42f, 0.24f, 0.10f, 1f), 2f);
                GUI.Label(corkRect, "CORK", centerBold);

                if (e != null)
                {
                    if (e.type == EventType.MouseDown && e.button == 0 && corkHit.Contains(mp))
                    {
                        _draggingCork = true;
                        e.Use();
                    }
                    else if (_draggingCork && (e.type == EventType.MouseDrag || e.type == EventType.MouseMove))
                    {
                        _cork01 = Mathf.Clamp01((mp.y - corkTopY - 16f) / (corkBotY - corkTopY));
                        if (_cork01 >= 0.94f)
                        {
                            SpawnBurst(cx, neck.y + 10f, 14, new Color(1f, 0.84f, 0.34f, 1f), 130f, 220f);
                            Complete(_score01, _score01 >= 0.95f ? "PERFECT POUR & CORK" : "CLEAN BOTTLE");
                        }
                        e.Use();
                    }
                    else if (e.type == EventType.MouseUp && e.button == 0)
                    {
                        _draggingCork = false;
                    }
                }
            }
        }

        private void FinishBourbonPour()
        {
            if (_pour01 >= 0.68f && _pour01 <= 0.86f) _score01 = 1.0f;
            else if (_pour01 >= 0.54f && _pour01 <= 0.93f) _score01 = 0.80f;
            else _score01 = 0.50f;
            _holdingPitcher = false;
            _subStep = 1;
        }

        // ================================================================== 3. HERB
        // Central emerald bud + 6 animated swaying yellow-green sugar leaves; click/swipe shears to drop leaves!
        private void DrawHerb(Rect area, Texture2D tex, Texture2D circ, GUIStyle title, GUIStyle body, GUIStyle centerBold, GUIStyle small)
        {
            int snipped = 0;
            for (int i = 0; i < 6; i++) if (_leafSnipped[i]) snipped++;

            GUI.Label(new Rect(area.x, area.y + 2f, area.width, 28f), "HEARTLAND GREEN · TRIM SWAYING SUGAR LEAVES", title);
            GUI.Label(new Rect(area.x, area.y + 30f, area.width, 22f),
                "Click or swipe the Trimming Shears across all 6 swaying yellow-green sugar leaves! (" + snipped + " / 6)", body);

            Rect stage = new Rect(area.x, area.y + 56f, area.width, area.height - 60f);
            VGrad(tex, stage, new Color(0.05f, 0.11f, 0.06f, 1f), new Color(0.03f, 0.06f, 0.04f, 1f), 8);
            Outline(tex, stage, new Color(0.34f, 0.90f, 0.44f, 0.45f), 2f);

            // Subtle kief-screen mesh lines
            for (float my = stage.y + 24f; my < stage.yMax - 12f; my += 22f)
                Box(tex, new Rect(stage.x + 12f, my, stage.width - 24f, 1f), new Color(0.30f, 0.65f, 0.34f, 0.10f));

            Event e = Event.current;
            Vector2 mp = e != null ? e.mousePosition : Vector2.zero;
            if (e != null)
            {
                if (e.type == EventType.MouseDown && e.button == 0 && stage.Contains(mp))
                {
                    _shearsSwiping = true;
                    _shearsSnapAnim = 1f;
                }
                else if (e.type == EventType.MouseUp && e.button == 0)
                {
                    _shearsSwiping = false;
                }
            }

            float cx = stage.x + stage.width * 0.5f;
            float cy = stage.y + stage.height * 0.52f;

            // Stem
            Box(tex, new Rect(cx - 7f, cy + 72f, 14f, 52f), new Color(0.34f, 0.44f, 0.20f, 1f));

            // 6 animated swaying yellow-green sugar leaves around edges
            Vector2[] offsets =
            {
                new Vector2(-134f, -72f), new Vector2(68f, -72f),
                new Vector2(-156f, -10f), new Vector2(90f, -10f),
                new Vector2(-128f,  52f), new Vector2(64f,  52f)
            };

            for (int i = 0; i < 6; i++)
            {
                float sway = Mathf.Sin(_animTime * 2.8f + i * 1.15f) * 7f;
                float lx = cx + offsets[i].x + (_leafSnipped[i] ? 0f : sway * 0.5f);
                float ly = cy + offsets[i].y + (_leafSnipped[i] ? _leafFallY[i] : sway);
                Rect lr = new Rect(lx, ly, 68f, 36f);

                if (_leafSnipped[i])
                {
                    if (_leafFade[i] > 0.02f)
                    {
                        Color fCol = new Color(0.68f, 0.78f, 0.24f, _leafFade[i]);
                        Box(tex, lr, fCol);
                        Box(tex, new Rect(lr.x + 8f, lr.y + 15f, lr.width - 16f, 4f), new Color(0.45f, 0.55f, 0.14f, _leafFade[i]));
                    }
                    continue;
                }

                bool hovered = lr.Contains(mp);
                if (hovered)
                {
                    SetHoverPill("✂ SNIP LEAF", new Color(0.82f, 1f, 0.30f, 1f));
                    Box(tex, new Rect(lr.x - 5f, lr.y - 5f, lr.width + 10f, lr.height + 10f), new Color(0.86f, 1f, 0.32f, 0.34f));
                }
                Color leafFill = hovered ? new Color(0.90f, 0.98f, 0.34f, 1f) : new Color(0.66f, 0.76f, 0.22f, 1f);
                Box(tex, new Rect(lr.x - 2f, lr.y - 2f, lr.width + 4f, lr.height + 4f), hovered ? new Color(1f, 0.98f, 0.68f, 1f) : new Color(0.95f, 0.88f, 0.36f, 0.85f));
                Box(tex, lr, leafFill);
                // Leaf central vein
                Box(tex, new Rect(lr.x + 8f, lr.y + 16f, lr.width - 16f, 3f), new Color(0.44f, 0.54f, 0.14f, 0.90f));
                GUI.Label(lr, "SNIP", centerBold);

                if (_shearsSwiping && hovered)
                {
                    _leafSnipped[i] = true;
                    _leafFallVy[i] = -55f;
                    _shearsSnapAnim = 1f;
                    SpawnBurst(lr.x + lr.width * 0.5f, lr.y + lr.height * 0.5f, 10, new Color(0.55f, 0.88f, 0.28f, 1f), 115f, 260f);

                    int done = 0;
                    for (int k = 0; k < 6; k++) if (_leafSnipped[k]) done++;
                    if (done >= 6) Complete(1.0f, "CLEAN MANICURE");
                }
            }

            // Detailed Central Emerald Bud (layered organic cola lobes, pistils, frosty trichomes)
            Color deep = new Color(0.11f, 0.44f, 0.16f, 1f);
            Color mid = new Color(0.20f, 0.64f, 0.25f, 1f);
            Color bright = new Color(0.42f, 0.88f, 0.38f, 1f);
            Circle(circ, cx, cy + 32f, 52f, deep);
            Circle(circ, cx - 36f, cy + 12f, 38f, mid);
            Circle(circ, cx + 36f, cy + 12f, 38f, mid);
            Circle(circ, cx, cy - 8f, 48f, mid);
            Circle(circ, cx - 24f, cy - 36f, 32f, bright);
            Circle(circ, cx + 24f, cy - 36f, 32f, bright);
            Circle(circ, cx, cy - 58f, 26f, bright);

            // Orange pistils & frosty trichome glints
            Color pistil = new Color(0.96f, 0.54f, 0.16f, 0.95f);
            Box(tex, new Rect(cx - 28f, cy - 22f, 14f, 3f), pistil);
            Box(tex, new Rect(cx + 14f, cy + 6f, 14f, 3f), pistil);
            Box(tex, new Rect(cx - 8f, cy - 50f, 12f, 3f), pistil);
            Box(tex, new Rect(cx - 22f, cy + 28f, 13f, 3f), pistil);
            for (int g = 0; g < 6; g++)
            {
                float gx = cx + Mathf.Sin(g * 1.9f) * 32f;
                float gy = cy - 10f + Mathf.Cos(g * 2.3f) * 38f;
                float ga = 0.55f + 0.45f * Mathf.Sin(_animTime * 6f + g);
                Circle(circ, gx, gy, 3f, new Color(0.95f, 1f, 0.95f, ga));
            }
            GUI.Label(new Rect(cx - 50f, cy - 18f, 100f, 36f), "PRIME\nBUD", centerBold);

            // Animated Trimming Shears following the mouse inside the tray
            if (stage.Contains(mp))
            {
                float openAngle = Mathf.Lerp(20f, 3f, _shearsSnapAnim);
                Matrix4x4 prevMat = GUI.matrix;
                GUIUtility.RotateAroundPivot(-openAngle, mp);
                Box(tex, new Rect(mp.x - 2f, mp.y - 28f, 5f, 32f), new Color(0.88f, 0.94f, 0.98f, 0.96f));
                GUI.matrix = prevMat;
                GUIUtility.RotateAroundPivot(openAngle, mp);
                Box(tex, new Rect(mp.x - 2f, mp.y - 28f, 5f, 32f), new Color(0.76f, 0.84f, 0.90f, 0.96f));
                GUI.matrix = prevMat;
                Circle(circ, mp.x - 9f, mp.y + 12f, 7f, new Color(0.24f, 0.76f, 0.36f, 0.95f));
                Circle(circ, mp.x + 9f, mp.y + 12f, 7f, new Color(0.24f, 0.76f, 0.36f, 0.95f));
                Circle(circ, mp.x, mp.y, 4f, Color.white);
            }
        }

        // ================================================================== 4. PODS
        // Drag glass syringe plunger downward to coil line -> drag black mouthpiece cap down until it snaps
        private void DrawPods(Rect area, Texture2D tex, Texture2D circ, GUIStyle title, GUIStyle body, GUIStyle centerBold, GUIStyle small)
        {
            GUI.Label(new Rect(area.x, area.y + 2f, area.width, 28f), "VAPE PODS · SYRINGE PLUNGER & SNAP MOUTHPIECE", title);
            string instr = _subStep == 0
                ? "Step 1: Drag the Glass Syringe Plunger downward to inject e-liquid to the green coil line!"
                : "Step 2: Drag the Black Mouthpiece Cap down onto the filled pod until it snaps shut!";
            GUI.Label(new Rect(area.x, area.y + 30f, area.width, 22f), instr, body);

            Rect stage = new Rect(area.x, area.y + 56f, area.width, area.height - 60f);
            VGrad(tex, stage, new Color(0.05f, 0.06f, 0.12f, 1f), new Color(0.08f, 0.04f, 0.10f, 1f), 8);
            Outline(tex, stage, new Color(0.22f, 0.92f, 0.98f, 0.45f), 2f);

            Event e = Event.current;
            Vector2 mp = e != null ? e.mousePosition : Vector2.zero;
            float cx = stage.x + stage.width * 0.46f;

            // Clear Vape Pod Chamber (bottom)
            float podW = 140f;
            float podH = 186f;
            float podX = cx - podW * 0.5f;
            float podY = stage.yMax - podH - 18f;
            Rect chamber = new Rect(podX + 8f, podY + 8f, podW - 16f, podH - 30f);

            Box(tex, new Rect(podX, podY, podW, podH - 18f), new Color(0.72f, 0.88f, 1f, 0.12f));

            // Glowing Cyan/Magenta E-Liquid rising in pod chamber
            float juiceH = chamber.height * Mathf.Clamp01(_plunger01);
            if (juiceH > 1f)
            {
                Rect jRect = new Rect(chamber.x, chamber.yMax - juiceH, chamber.width, juiceH);
                Color topC = _plunger01 > 0.86f ? new Color(1f, 0.24f, 0.34f, 0.94f) : new Color(0.16f, 0.94f, 0.98f, 0.92f);
                Color botC = _plunger01 > 0.86f ? new Color(0.64f, 0.10f, 0.22f, 0.96f) : new Color(0.90f, 0.22f, 0.84f, 0.94f);
                VGrad(tex, jRect, topC, botC, 10);

                for (int b = 0; b < 5; b++)
                {
                    float bx = chamber.x + 14f + (b % 2 == 0 ? 10f : chamber.width - 36f) + Mathf.Sin(_animTime * 4f + b) * 4f;
                    float by = jRect.yMax - ((_animTime * 40f + b * 22f) % Mathf.Max(12f, juiceH));
                    Circle(circ, bx, by, 3.2f, new Color(0.88f, 1f, 1f, 0.70f));
                }
            }

            // Central Atomizer Chimney & Cotton Coil
            Box(tex, new Rect(cx - 11f, chamber.y, 22f, chamber.height), new Color(0.46f, 0.52f, 0.60f, 0.88f));
            Box(tex, new Rect(cx - 7f, chamber.yMax - 48f, 14f, 34f), new Color(0.92f, 0.90f, 0.86f, 0.92f));
            Box(tex, new Rect(cx - 14f, chamber.yMax - 52f, 28f, 6f), new Color(0.76f, 0.82f, 0.90f, 0.95f));

            // Green Coil Target Band (0.64..0.84)
            float zBot = chamber.yMax - chamber.height * 0.64f;
            float zTop = chamber.yMax - chamber.height * 0.84f;
            Rect zRect = new Rect(podX - 8f, zTop, podW + 16f, zBot - zTop);
            Box(tex, zRect, new Color(0.20f, 0.86f, 0.48f, 0.25f));
            Outline(tex, zRect, new Color(0.32f, 1f, 0.56f, 0.96f), 2f);

            // Acrylic outer frame + gold base contacts
            Outline(tex, new Rect(podX, podY, podW, podH - 18f), new Color(0.72f, 0.90f, 1f, 0.78f), 2.5f);
            Box(tex, new Rect(podX + 4f, podY + podH - 18f, podW - 8f, 18f), new Color(0.14f, 0.15f, 0.19f, 1f));
            Circle(circ, cx - 26f, podY + podH - 9f, 5f, new Color(0.95f, 0.78f, 0.26f, 1f));
            Circle(circ, cx + 26f, podY + podH - 9f, 5f, new Color(0.95f, 0.78f, 0.26f, 1f));

            // Right readout panel
            float rx = podX + podW + 30f;
            GUI.Label(new Rect(rx, zTop - 2f, 200f, 22f), "◄ COIL TARGET LINE", small);
            Rect rBox = new Rect(rx, podY + 64f, 190f, 70f);
            Box(tex, rBox, new Color(0.08f, 0.09f, 0.14f, 0.94f));
            Outline(tex, rBox, new Color(0.22f, 0.90f, 0.98f, 0.80f), 1.5f);
            GUI.Label(new Rect(rBox.x, rBox.y + 8f, rBox.width, 24f),
                (_plunger01 * 2.0f).ToString("0.00", CultureInfo.InvariantCulture) + " / 2.00 mL", centerBold);
            string podSt = _plunger01 > 0.86f ? "FLOODED!" : (_plunger01 >= 0.64f ? "COIL LINE!" : "0.8Ω MESH COIL");
            GUI.Label(new Rect(rBox.x, rBox.y + 36f, rBox.width, 22f), podSt, centerBold);

            if (_subStep == 0)
            {
                // Glass Syringe above pod with draggable Plunger
                float syrW = 54f;
                float syrH = 92f;
                float syrX = cx - syrW * 0.5f;
                float syrY = podY - syrH - 28f;
                float remain = Mathf.Clamp01(1f - _plunger01);

                // Barrel & remaining liquid
                Box(tex, new Rect(syrX, syrY, syrW, syrH), new Color(0.80f, 0.92f, 1f, 0.18f));
                float syrLiqH = (syrH - 8f) * remain;
                VGrad(tex, new Rect(syrX + 4f, syrY + syrH - 4f - syrLiqH, syrW - 8f, syrLiqH),
                    new Color(0.16f, 0.94f, 0.98f, 0.90f), new Color(0.90f, 0.24f, 0.84f, 0.90f), 6);
                Outline(tex, new Rect(syrX, syrY, syrW, syrH), new Color(0.78f, 0.90f, 1f, 0.78f), 2f);
                // Needle
                Box(tex, new Rect(cx - 2f, syrY + syrH, 4f, 32f), new Color(0.86f, 0.92f, 0.96f, 0.95f));
                if (_draggingPlunger)
                {
                    Box(tex, new Rect(cx - 2.5f, syrY + syrH + 26f, 5f, Mathf.Max(6f, chamber.yMax - juiceH - (syrY + syrH + 26f))),
                        new Color(0.24f, 0.96f, 1f, 0.95f));
                }

                // Plunger handle (drag downward!)
                float handleTop = syrY - 34f;
                float handleBot = syrY + syrH - 28f;
                float handleY = Mathf.Lerp(handleTop, handleBot, _plunger01);
                // Plunger rubber stopper + rod
                float stopperY = syrY + 4f + _plunger01 * (syrH - 14f);
                Box(tex, new Rect(cx - 5f, handleY + 12f, 10f, Mathf.Max(4f, stopperY - (handleY + 12f))), new Color(0.78f, 0.84f, 0.90f, 0.92f));
                Box(tex, new Rect(syrX + 5f, stopperY, syrW - 10f, 8f), new Color(0.18f, 0.20f, 0.24f, 1f));

                Rect handleRect = new Rect(cx - 34f, handleY, 68f, 18f);
                Rect handleHit = new Rect(handleRect.x - 18f, handleRect.y - 16f, handleRect.width + 36f, handleRect.height + 34f);
                bool hoverPlunger = handleHit.Contains(mp);
                if (hoverPlunger && !_draggingPlunger)
                {
                    SetHoverPill("↓ DRAG PLUNGER DOWN", new Color(0.20f, 0.96f, 1f, 1f));
                }
                if (hoverPlunger || _draggingPlunger)
                {
                    Rect pGlow = new Rect(handleRect.x - 5f, handleRect.y - 5f, handleRect.width + 10f, handleRect.height + 10f);
                    Box(tex, pGlow, new Color(0.18f, 0.94f, 1f, 0.32f));
                    Outline(tex, pGlow, new Color(0.32f, 0.98f, 1f, 1f), 2f);
                }
                Box(tex, handleRect, _draggingPlunger || hoverPlunger ? new Color(0.32f, 0.96f, 1f, 1f) : new Color(0.76f, 0.84f, 0.92f, 1f));
                Outline(tex, handleRect, Color.white, 1.5f);

                GUI.Label(new Rect(cx + 46f, handleY - 2f, 190f, 24f), "◄ DRAG PLUNGER DOWN", small);

                if (e != null)
                {
                    if (e.type == EventType.MouseDown && e.button == 0 && handleHit.Contains(mp))
                    {
                        _draggingPlunger = true;
                        e.Use();
                    }
                    else if (_draggingPlunger && (e.type == EventType.MouseDrag || e.type == EventType.MouseMove))
                    {
                        float nextP = Mathf.Clamp01((mp.y - handleTop) / (handleBot - handleTop));
                        if (nextP > _plunger01)
                        {
                            _plunger01 = nextP;
                            _plungerMoved = true;
                        }
                        if (_plunger01 >= 0.99f) FinishPodInject();
                        e.Use();
                    }
                    else if (e.type == EventType.MouseUp && e.button == 0 && _draggingPlunger)
                    {
                        _draggingPlunger = false;
                        if (_plungerMoved && _plunger01 >= 0.25f) FinishPodInject();
                        e.Use();
                    }
                }
            }
            else
            {
                // Step 2: Drag Black Mouthpiece Cap downward onto the pod until it snaps!
                float capTopY = podY - 96f;
                float capBotY = podY - 28f;
                float capY = Mathf.Lerp(capTopY, capBotY, _cap01);
                Rect capRect = new Rect(podX - 2f, capY, podW + 4f, 34f);
                Rect capHit = new Rect(capRect.x - 16f, capRect.y - 14f, capRect.width + 32f, capRect.height + 28f);
                bool hoverCap = capHit.Contains(mp);
                if (hoverCap && !_draggingCap)
                {
                    SetHoverPill("↓ DRAG TO SNAP", new Color(0.24f, 0.96f, 1f, 1f));
                }

                float pulse = 0.6f + 0.4f * Mathf.Sin(_animTime * 9f);
                GUI.color = new Color(0.32f, 0.96f, 1f, pulse);
                GUI.Label(new Rect(cx - 120f, capTopY - 26f, 240f, 24f), "▼ DRAG CAP DOWN TO SNAP ▼", centerBold);
                GUI.color = Color.white;

                if (hoverCap || _draggingCap)
                {
                    Rect cGlow = new Rect(capRect.x - 5f, capRect.y - 5f, capRect.width + 10f, capRect.height + 10f);
                    Box(tex, cGlow, new Color(0.20f, 0.94f, 1f, 0.28f));
                    Outline(tex, cGlow, new Color(0.36f, 0.98f, 1f, 1f), 2f);
                }

                VGrad(tex, capRect, new Color(0.22f, 0.24f, 0.28f, 1f), new Color(0.08f, 0.09f, 0.12f, 1f), 6);
                // Ergonomic mouthpiece lip
                Box(tex, new Rect(cx - 34f, capRect.y - 12f, 68f, 14f), new Color(0.14f, 0.15f, 0.19f, 1f));
                Outline(tex, capRect, _draggingCap || hoverCap ? new Color(0.32f, 0.96f, 1f, 1f) : new Color(0.45f, 0.50f, 0.58f, 0.9f), 2f);
                GUI.Label(capRect, "MOUTHPIECE CAP", centerBold);

                if (e != null)
                {
                    if (e.type == EventType.MouseDown && e.button == 0 && capHit.Contains(mp))
                    {
                        _draggingCap = true;
                        e.Use();
                    }
                    else if (_draggingCap && (e.type == EventType.MouseDrag || e.type == EventType.MouseMove))
                    {
                        _cap01 = Mathf.Clamp01((mp.y - capTopY - 14f) / (capBotY - capTopY));
                        if (_cap01 >= 0.94f)
                        {
                            SpawnBurst(cx, podY, 14, new Color(0.28f, 0.96f, 1f, 1f), 140f, 220f);
                            Complete(_score01, _score01 >= 0.95f ? "PERFECT POD FILL" : "FILLED POD");
                        }
                        e.Use();
                    }
                    else if (e.type == EventType.MouseUp && e.button == 0)
                    {
                        _draggingCap = false;
                    }
                }
            }
        }

        private void FinishPodInject()
        {
            if (_plunger01 >= 0.64f && _plunger01 <= 0.84f) _score01 = 1.0f;
            else if (_plunger01 >= 0.50f && _plunger01 <= 0.92f) _score01 = 0.80f;
            else _score01 = 0.50f;
            _draggingPlunger = false;
            _subStep = 1;
        }

        // ================================================================== 5. PARTS
        // Steel turbo hub held by 4 rusted hex bolts — click & hold wrench on each bolt to rotate/unscrew with sparks!
        private void DrawParts(Rect area, Texture2D tex, Texture2D circ, GUIStyle title, GUIStyle body, GUIStyle centerBold, GUIStyle small)
        {
            int doneBolts = 0;
            for (int i = 0; i < 4; i++) if (_boltPopped[i]) doneBolts++;

            GUI.Label(new Rect(area.x, area.y + 2f, area.width, 28f), "CHOP SHOP · WRENCH 4 RUSTED HEX BOLTS", title);
            GUI.Label(new Rect(area.x, area.y + 30f, area.width, 22f),
                "Click & HOLD the Wrench on each rusted hex bolt to rotate & unscrew it off the turbo hub! (" + doneBolts + " / 4 Bolts)", body);

            Rect stage = new Rect(area.x, area.y + 56f, area.width, area.height - 60f);
            VGrad(tex, stage, new Color(0.09f, 0.08f, 0.07f, 1f), new Color(0.05f, 0.04f, 0.04f, 1f), 8);
            Outline(tex, stage, new Color(0.98f, 0.58f, 0.22f, 0.45f), 2f);

            Event e = Event.current;
            Vector2 mp = e != null ? e.mousePosition : Vector2.zero;

            float cx = stage.x + stage.width * 0.5f;
            float cy = stage.y + stage.height * 0.52f;

            // Steel Turbo Hub Housing
            Rect hub = new Rect(cx - 175f, cy - 130f, 350f, 260f);
            VGrad(tex, hub, new Color(0.34f, 0.36f, 0.40f, 1f), new Color(0.20f, 0.22f, 0.25f, 1f), 10);
            Outline(tex, hub, new Color(0.56f, 0.60f, 0.66f, 0.90f), 3f);

            // Central Compressor Turbine Impeller
            Circle(circ, cx, cy, 76f, new Color(0.14f, 0.15f, 0.18f, 1f));
            Circle(circ, cx, cy, 62f, new Color(0.26f, 0.28f, 0.32f, 1f));
            Matrix4x4 prevMat = GUI.matrix;
            GUIUtility.RotateAroundPivot(_animTime * (doneBolts * 35f + 18f), new Vector2(cx, cy));
            for (int b = 0; b < 6; b++)
            {
                GUIUtility.RotateAroundPivot(60f, new Vector2(cx, cy));
                Box(tex, new Rect(cx - 5f, cy - 54f, 10f, 44f), new Color(0.68f, 0.72f, 0.78f, 0.90f));
            }
            GUI.matrix = prevMat;
            Circle(circ, cx, cy, 18f, new Color(0.42f, 0.46f, 0.52f, 1f));
            GUI.Label(new Rect(cx - 60f, cy + 84f, 120f, 22f), "TURBO HUB", centerBold);

            // 4 Rusted Hex Bolts at corners
            Vector2[] bOffsets =
            {
                new Vector2(-128f, -86f), new Vector2(128f, -86f),
                new Vector2(-128f,  86f), new Vector2(128f,  86f)
            };

            for (int i = 0; i < 4; i++)
            {
                float bx = cx + bOffsets[i].x;
                float by = cy + bOffsets[i].y;

                // Empty threaded bolt hole underneath
                Circle(circ, bx, by, 18f, new Color(0.08f, 0.08f, 0.10f, 1f));

                if (_boltPopped[i])
                {
                    // Flying popped bolt
                    float px = bx + _boltPopX[i];
                    float py = by + _boltPopY[i];
                    if (stage.Contains(new Vector2(px, py)))
                    {
                        Circle(circ, px, py, 16f, new Color(0.76f, 0.48f, 0.24f, 0.85f));
                        Circle(circ, px, py, 7f, new Color(0.28f, 0.24f, 0.20f, 0.85f));
                    }
                    continue;
                }

                float prog = _boltProgress[i];
                Rect hit = new Rect(bx - 36f, by - 36f, 72f, 72f);
                bool hovered = hit.Contains(mp);
                bool active = _activeBolt == i;
                if (hovered && !active)
                {
                    SetHoverPill("HOLD TO UNBOLT", new Color(1f, 0.64f, 0.16f, 1f));
                }

                // Hot amber hover glow around rusted bolt
                if (hovered || active)
                {
                    Circle(circ, bx, by, 34f, new Color(1f, 0.58f, 0.12f, active ? 0.42f : 0.30f));
                    Circle(circ, bx, by, 27f, new Color(1f, 0.80f, 0.28f, 0.36f));
                }

                // Spawn flying orange sparks while wrenching
                if (active && _boltSparkTimer <= 0f)
                {
                    _boltSparkTimer = 0.045f;
                    SpawnBurst(bx, by, 3, new Color(1f, 0.64f, 0.16f, 1f), 145f, 260f);
                }

                // Rotating rusted hex bolt graphic
                float angle = prog * 540f;
                float backingOut = prog * 6f;
                Color rustCol = Color.Lerp(hovered ? new Color(0.86f, 0.46f, 0.16f, 1f) : new Color(0.56f, 0.26f, 0.12f, 1f), new Color(1f, 0.72f, 0.24f, 1f), prog);
                Matrix4x4 bm = GUI.matrix;
                GUIUtility.RotateAroundPivot(angle, new Vector2(bx, by - backingOut));
                Box(tex, new Rect(bx - 20f, by - backingOut - 20f, 40f, 40f), rustCol);
                GUIUtility.RotateAroundPivot(45f, new Vector2(bx, by - backingOut));
                Box(tex, new Rect(bx - 20f, by - backingOut - 20f, 40f, 40f), rustCol);
                GUI.matrix = bm;
                Circle(circ, bx, by - backingOut, 9f, new Color(0.18f, 0.14f, 0.12f, 1f));

                // Progress bar under bolt
                Box(tex, new Rect(bx - 28f, by + 26f, 56f, 7f), new Color(0.12f, 0.12f, 0.14f, 1f));
                Box(tex, new Rect(bx - 28f, by + 26f, 56f * prog, 7f), new Color(1f, 0.68f, 0.20f, 1f));

                // Steel Wrench gripping bolt when hovered or actively unscrewing
                if (hovered || active)
                {
                    Matrix4x4 wm = GUI.matrix;
                    float wAng = active ? (angle * 0.45f) : (i % 2 == 0 ? -35f : 215f);
                    GUIUtility.RotateAroundPivot(wAng, new Vector2(bx, by));
                    Box(tex, new Rect(bx + 12f, by - 7f, 66f, 14f), new Color(0.80f, 0.84f, 0.90f, 0.96f));
                    Circle(circ, bx + 78f, by, 10f, new Color(0.76f, 0.80f, 0.86f, 0.96f));
                    Outline(tex, new Rect(bx - 22f, by - 16f, 36f, 32f), new Color(0.88f, 0.92f, 0.96f, 0.96f), 4f);
                    GUI.matrix = wm;
                }

                if (e != null && e.type == EventType.MouseDown && e.button == 0 && hit.Contains(mp))
                {
                    _activeBolt = i;
                    e.Use();
                }
                else if (e != null && e.type == EventType.MouseUp && e.button == 0 && _activeBolt == i)
                {
                    _activeBolt = -1;
                    e.Use();
                }
            }
        }

        // ================================================================== 6. CAPS
        // Drag mist spray bottle across substrate tray (0->100% humidity, 5 glowing mushrooms sprout) -> click/drag each cap into curing jar
        private void DrawCaps(Rect area, Texture2D tex, Texture2D circ, GUIStyle title, GUIStyle body, GUIStyle centerBold, GUIStyle small)
        {
            int jarred = 0;
            for (int i = 0; i < 5; i++) if (_capJarred[i]) jarred++;

            GUI.Label(new Rect(area.x, area.y + 2f, area.width, 28f), "SHROOM CAPS · MIST SUBSTRATE & HARVEST TO CURING JAR", title);
            string instr = _subStep == 0
                ? "Step 1: Drag the Mist Spray Bottle across the substrate tray to raise humidity to 100%! (" + Mathf.RoundToInt(_humidity01 * 100f) + "%)"
                : "Step 2: Drag (or click) all 5 glowing mushroom caps into the glass Curing Jar! (" + jarred + " / 5)";
            GUI.Label(new Rect(area.x, area.y + 30f, area.width, 22f), instr, body);

            Rect stage = new Rect(area.x, area.y + 56f, area.width, area.height - 60f);
            VGrad(tex, stage, new Color(0.05f, 0.04f, 0.12f, 1f), new Color(0.03f, 0.06f, 0.09f, 1f), 8);
            Outline(tex, stage, new Color(0.58f, 0.44f, 1f, 0.45f), 2f);

            Event e = Event.current;
            Vector2 mp = e != null ? e.mousePosition : Vector2.zero;

            // Substrate tray on bottom-left
            Rect tray = new Rect(stage.x + 36f, stage.yMax - 96f, stage.width - 250f, 76f);
            VGrad(tex, tray, new Color(0.18f, 0.12f, 0.10f, 1f), new Color(0.10f, 0.07f, 0.06f, 1f), 6);
            Outline(tex, tray, new Color(0.45f, 0.36f, 0.65f, 0.80f), 2f);
            // Mycelium flecks
            for (int m = 0; m < 12; m++)
                Circle(circ, tray.x + 22f + m * ((tray.width - 44f) / 11f), tray.y + 22f + (m % 3) * 14f, 3.5f, new Color(0.84f, 0.90f, 1f, 0.28f));

            // Humidity bar along bottom of tray
            Box(tex, new Rect(tray.x + 10f, tray.yMax - 16f, tray.width - 20f, 10f), new Color(0.08f, 0.08f, 0.12f, 1f));
            Box(tex, new Rect(tray.x + 10f, tray.yMax - 16f, (tray.width - 20f) * _humidity01, 10f), new Color(0.24f, 0.92f, 1f, 0.92f));

            // Curing Jar on right side
            Rect jar = new Rect(stage.xMax - 186f, stage.y + 104f, 152f, 224f);
            Rect jarDrop = new Rect(jar.x - 24f, jar.y - 28f, jar.width + 48f, jar.height + 40f);
            bool hoverJar = _draggingCapIdx >= 0 && jarDrop.Contains(mp);

            Box(tex, new Rect(jar.x + 20f, jar.y - 18f, jar.width - 40f, 20f), new Color(0.80f, 0.64f, 0.26f, 1f)); // Brass lid ring
            Box(tex, jar, new Color(0.75f, 0.88f, 1f, 0.14f));
            Outline(tex, jar, hoverJar ? new Color(0.36f, 1f, 0.58f, 1f) : new Color(0.70f, 0.86f, 1f, 0.72f), hoverJar ? 3f : 2f);
            // Jarred glowing caps stacked inside
            for (int j = 0; j < jarred; j++)
            {
                float jx = jar.x + 38f + (j % 2) * 52f;
                float jy = jar.yMax - 28f - (j / 2) * 34f;
                Color cCol = j % 2 == 0 ? new Color(0.24f, 0.94f, 0.98f, 1f) : new Color(0.72f, 0.36f, 1f, 1f);
                Circle(circ, jx, jy, 18f, cCol);
                Circle(circ, jx - 5f, jy - 5f, 4f, Color.white);
            }
            GUI.Label(new Rect(jar.x, jar.yMax - 28f, jar.width, 24f), "JAR: " + jarred + " / 5", centerBold);
            GUI.Label(new Rect(jar.x, jar.y - 42f, jar.width, 22f), hoverJar ? "▼ DROP CAP ▼" : "CURING JAR", centerBold);

            // 5 Glowing Cyan/Violet Mushrooms sprouting upward as humidity rises!
            float spacing = (tray.width - 60f) / 5f;
            for (int i = 0; i < 5; i++)
            {
                if (_capJarred[i] || _draggingCapIdx == i) continue;
                float grow01 = Mathf.Clamp01((_humidity01 - (0.12f + i * 0.10f)) / 0.45f);
                if (grow01 <= 0.02f) continue;

                float mx = tray.x + 30f + i * spacing + spacing * 0.5f;
                float stemH = Mathf.Lerp(10f, 78f + (i % 2) * 20f, grow01);
                float capR = Mathf.Lerp(8f, 28f, grow01);
                Color capCol = i % 2 == 0 ? new Color(0.22f, 0.94f, 0.98f, 1f) : new Color(0.72f, 0.36f, 1f, 1f);

                Rect capHit = new Rect(mx - capR - 8f, tray.y + 6f - stemH - capR - 8f, (capR + 8f) * 2f, (capR + 8f) * 2f);
                bool hoverCap = _subStep == 1 && _draggingCapIdx < 0 && capHit.Contains(mp);
                if (hoverCap)
                {
                    SetHoverPill("DRAG TO JAR", new Color(0.56f, 0.80f, 1f, 1f));
                }

                DrawGlowingMushroom(tex, circ, mx, tray.y + 6f, stemH, capR, capCol, _subStep == 1, hoverCap);

                if (_subStep == 1)
                {
                    if (e != null && e.type == EventType.MouseDown && e.button == 0 && capHit.Contains(mp))
                    {
                        _draggingCapIdx = i;
                        e.Use();
                    }
                }
            }

            // Actively dragged mushroom cap
            if (_draggingCapIdx >= 0)
            {
                Color cCol = _draggingCapIdx % 2 == 0 ? new Color(0.22f, 0.94f, 0.98f, 1f) : new Color(0.72f, 0.36f, 1f, 1f);
                Circle(circ, mp.x, mp.y, 34f, new Color(cCol.r, cCol.g, cCol.b, 0.25f));
                Circle(circ, mp.x, mp.y, 24f, cCol);
                Circle(circ, mp.x - 7f, mp.y - 6f, 5f, Color.white);

                if (e != null && e.type == EventType.MouseUp && e.button == 0)
                {
                    // Drop in jar OR quick-click plucks into jar cleanly
                    _capJarred[_draggingCapIdx] = true;
                    SpawnBurst(jar.x + jar.width * 0.5f, jar.y + 40f, 10, cCol, 100f, 180f);
                    _draggingCapIdx = -1;
                    int nowJarred = 0;
                    for (int k = 0; k < 5; k++) if (_capJarred[k]) nowJarred++;
                    if (nowJarred >= 5) Complete(1.0f, "PRIME FLUSH");
                    e.Use();
                }
            }

            // Step 1: Draggable Mist Spray Bottle across the top of the tray
            if (_subStep == 0)
            {
                float bx = Mathf.Lerp(tray.x + 28f, tray.xMax - 28f, _bottleX01);
                float by = stage.y + 38f;
                Rect bottleRect = new Rect(bx - 28f, by, 56f, 76f);
                Rect bottleHit = new Rect(bottleRect.x - 22f, bottleRect.y - 16f, bottleRect.width + 44f, bottleRect.height + 32f);
                bool hoverBottle = bottleHit.Contains(mp);
                if (hoverBottle && !_draggingBottle)
                {
                    SetHoverPill("SWEEP TO MIST", new Color(0.24f, 0.94f, 1f, 1f));
                }

                // Guide text
                GUI.Label(new Rect(tray.x, stage.y + 10f, tray.width, 22f), "◄  DRAG MIST SPRAY BOTTLE ACROSS TRAY  ►", centerBold);

                if (hoverBottle || _draggingBottle)
                {
                    Rect bGlow = new Rect(bottleRect.x - 5f, bottleRect.y - 18f, bottleRect.width + 10f, bottleRect.height + 23f);
                    Box(tex, bGlow, new Color(0.20f, 0.92f, 1f, 0.24f));
                    Outline(tex, bGlow, new Color(0.36f, 0.98f, 1f, 1f), 2f);
                }

                // Bottle trigger nozzle + body
                Box(tex, new Rect(bx - 12f, by - 14f, 24f, 16f), new Color(0.84f, 0.88f, 0.94f, 1f));
                Box(tex, new Rect(bx - 26f, by - 12f, 16f, 8f), new Color(0.24f, 0.90f, 0.98f, 1f));
                VGrad(tex, bottleRect, new Color(0.24f, 0.78f, 0.94f, 0.95f), new Color(0.14f, 0.44f, 0.72f, 0.95f), 6);
                Outline(tex, bottleRect, _draggingBottle || hoverBottle ? Color.white : new Color(0.45f, 0.92f, 1f, 0.9f), 2f);
                GUI.Label(bottleRect, "MIST", centerBold);

                if (e != null)
                {
                    if (e.type == EventType.MouseDown && e.button == 0 && bottleHit.Contains(mp))
                    {
                        _draggingBottle = true;
                        _lastBottleX = _bottleX01;
                        e.Use();
                    }
                    else if (_draggingBottle && (e.type == EventType.MouseDrag || e.type == EventType.MouseMove))
                    {
                        _bottleX01 = Mathf.Clamp01((mp.x - (tray.x + 28f)) / Mathf.Max(10f, tray.width - 56f));
                        float delta = Mathf.Abs(_bottleX01 - _lastBottleX);
                        if (delta > 0.004f)
                        {
                            _humidity01 = Mathf.Min(1f, _humidity01 + delta * 0.58f);
                            _lastBottleX = _bottleX01;
                            if (_mistTimer <= 0f)
                            {
                                _mistTimer = 0.035f;
                                SpawnBurst(bx, by + 76f, 3, new Color(0.42f, 0.94f, 1f, 0.85f), 65f, 180f);
                            }
                            if (_humidity01 >= 1f)
                            {
                                _draggingBottle = false;
                                _subStep = 1;
                            }
                        }
                        e.Use();
                    }
                    else if (e.type == EventType.MouseUp && e.button == 0)
                    {
                        _draggingBottle = false;
                    }
                }
            }
        }

        private void DrawGlowingMushroom(Texture2D tex, Texture2D circ, float cx, float baseY, float stemH, float capR, Color capCol, bool ready, bool hovered)
        {
            Box(tex, new Rect(cx - 6f, baseY - stemH, 12f, stemH), new Color(0.88f, 0.90f, 0.96f, 0.95f));
            if (hovered)
            {
                Circle(circ, cx, baseY - stemH, capR * 1.75f, new Color(0.54f, 0.74f, 1f, 0.40f));
                Circle(circ, cx, baseY - stemH, capR * 1.25f, new Color(0.86f, 0.96f, 1f, 0.55f));
            }
            float pulse = ready ? (0.28f + 0.14f * Mathf.Sin(_animTime * 7f)) : 0.16f;
            Circle(circ, cx, baseY - stemH, capR * 1.45f, new Color(capCol.r, capCol.g, capCol.b, pulse));
            Circle(circ, cx, baseY - stemH, capR, hovered ? Color.Lerp(capCol, Color.white, 0.28f) : capCol);
            Circle(circ, cx - capR * 0.32f, baseY - stemH - capR * 0.22f, capR * 0.18f, new Color(0.95f, 1f, 1f, 0.90f));
            Circle(circ, cx + capR * 0.28f, baseY - stemH - capR * 0.12f, capR * 0.14f, new Color(0.95f, 1f, 1f, 0.85f));
        }

        // ================================================================== 7. ELIXIR
        // Drag Bunsen burner heat dial slider to keep bubbling blue flask temp in condensation sweet-spot -> 100%
        private void DrawElixir(Rect area, Texture2D tex, Texture2D circ, GUIStyle title, GUIStyle body, GUIStyle centerBold, GUIStyle small)
        {
            GUI.Label(new Rect(area.x, area.y + 2f, area.width, 28f), "LAB ELIXIR · REGULATE BUNSEN HEAT DIAL", title);
            GUI.Label(new Rect(area.x, area.y + 30f, area.width, 22f),
                "Drag the Bunsen Burner Heat Dial Slider to hold the bubbling flask inside the BLUE sweet-spot until 100%!", body);

            Rect stage = new Rect(area.x, area.y + 56f, area.width, area.height - 60f);
            VGrad(tex, stage, new Color(0.04f, 0.07f, 0.13f, 1f), new Color(0.02f, 0.04f, 0.08f, 1f), 8);
            Outline(tex, stage, new Color(0.24f, 0.78f, 1f, 0.45f), 2f);

            Event e = Event.current;
            Vector2 mp = e != null ? e.mousePosition : Vector2.zero;

            // Left-center: Bubbling Blue Condenser Flask + Bunsen Burner
            float cx = stage.x + stage.width * 0.30f;
            float baseY = stage.yMax - 88f;

            // Bunsen burner + dynamic flame scaled by _dial01
            Box(tex, new Rect(cx - 28f, baseY, 56f, 10f), new Color(0.34f, 0.38f, 0.44f, 1f));
            Box(tex, new Rect(cx - 8f, baseY - 22f, 16f, 22f), new Color(0.50f, 0.54f, 0.60f, 1f));
            float flameH = Mathf.Lerp(8f, 38f, _dial01) + Mathf.Sin(_animTime * 24f) * 3f;
            Color outerFlame = _dial01 > 0.78f ? new Color(1f, 0.42f, 0.16f, 0.90f) : new Color(0.20f, 0.72f, 1f, 0.88f);
            Circle(circ, cx, baseY - 24f - flameH * 0.35f, flameH * 0.48f, outerFlame);
            Circle(circ, cx, baseY - 24f - flameH * 0.18f, flameH * 0.25f, new Color(0.90f, 0.98f, 1f, 0.95f));

            // Round-bottom flask
            float bulbR = 66f;
            float bulbCy = baseY - 94f;
            float neckW = 48f;
            float neckH = 74f;
            float neckY = bulbCy - bulbR - neckH + 14f;

            // Side condenser tube dripping purified droplets
            Box(tex, new Rect(cx + neckW * 0.5f, neckY + 20f, 76f, 9f), new Color(0.70f, 0.90f, 1f, 0.45f));
            Box(tex, new Rect(cx + neckW * 0.5f + 67f, neckY + 20f, 9f, 72f), new Color(0.70f, 0.90f, 1f, 0.45f));
            if (_temp01 >= 0.46f && _temp01 <= 0.76f)
            {
                float dripY = neckY + 92f + ((_dripPhase % 1f) * 60f);
                Circle(circ, cx + neckW * 0.5f + 71f, dripY, 4.5f, new Color(0.24f, 0.96f, 1f, 0.95f));
            }

            // Glass flask silhouette + bubbling electric-blue liquid
            Circle(circ, cx, bulbCy, bulbR + 3f, new Color(0.72f, 0.90f, 1f, 0.26f));
            Circle(circ, cx, bulbCy, bulbR, new Color(0.06f, 0.10f, 0.16f, 0.95f));
            Box(tex, new Rect(cx - neckW * 0.5f, neckY, neckW, neckH + 16f), new Color(0.06f, 0.10f, 0.16f, 0.95f));

            bool inSweet = _temp01 >= 0.46f && _temp01 <= 0.76f;
            bool tooHot = _temp01 > 0.84f;
            Color liqCol = tooHot ? new Color(1f, 0.28f, 0.44f, 0.92f) : (inSweet ? new Color(0.20f, 0.92f, 1f, 0.94f) : new Color(0.14f, 0.48f, 0.92f, 0.90f));
            Circle(circ, cx, bulbCy + 8f, bulbR - 8f, liqCol);

            // Animated boiling bubbles
            float bubSpeed = Mathf.Lerp(20f, 95f, _temp01);
            for (int b = 0; b < 8; b++)
            {
                float bx = cx + Mathf.Sin(_animTime * 4f + b * 1.3f) * 34f;
                float by = bulbCy + bulbR - 14f - ((_animTime * bubSpeed + b * 19f) % (bulbR * 1.4f));
                Circle(circ, bx, by, 4f, new Color(0.88f, 0.98f, 1f, 0.82f));
            }
            Outline(tex, new Rect(cx - neckW * 0.5f, neckY, neckW, neckH), new Color(0.72f, 0.92f, 1f, 0.72f), 2f);

            // Right side: Thermometer Gauge + Distillation Progress
            float rx = stage.x + stage.width * 0.52f;
            float rw = stage.width * 0.43f;

            GUI.Label(new Rect(rx, stage.y + 24f, rw, 22f), "FLASK TEMPERATURE (" + Mathf.RoundToInt(Mathf.Lerp(25f, 145f, _temp01)) + "°C)", centerBold);
            Rect tempBar = new Rect(rx, stage.y + 52f, rw, 42f);
            Box(tex, tempBar, new Color(0.12f, 0.12f, 0.16f, 1f));
            // Condensation sweet-spot band (0.46..0.76)
            Box(tex, new Rect(tempBar.x + tempBar.width * 0.46f, tempBar.y, tempBar.width * 0.30f, tempBar.height), new Color(0.20f, 0.82f, 1f, 0.42f));
            Outline(tex, new Rect(tempBar.x + tempBar.width * 0.46f, tempBar.y, tempBar.width * 0.30f, tempBar.height), new Color(0.35f, 0.95f, 1f, 0.95f), 2f);
            // Red danger zone (> 0.84)
            Box(tex, new Rect(tempBar.x + tempBar.width * 0.84f, tempBar.y, tempBar.width * 0.16f, tempBar.height), new Color(0.95f, 0.22f, 0.24f, 0.38f));
            // Needle
            float nx = tempBar.x + tempBar.width * _temp01 - 4f;
            Box(tex, new Rect(nx, tempBar.y - 6f, 8f, tempBar.height + 12f), tooHot ? Color.red : (inSweet ? new Color(0.36f, 1f, 0.58f, 1f) : Color.white));

            string statusTxt = tooHot ? "OVERHEATING! LOWER DIAL" : (inSweet ? "CONDENSING PERFECTLY!" : "ADJUST HEAT DIAL INTO BLUE ZONE");
            GUI.Label(new Rect(rx, tempBar.yMax + 8f, rw, 22f), statusTxt, centerBold);

            // Distillation progress bar
            Rect distBar = new Rect(rx, stage.y + 146f, rw, 36f);
            Box(tex, distBar, new Color(0.10f, 0.11f, 0.15f, 1f));
            Box(tex, new Rect(distBar.x, distBar.y, distBar.width * _distill01, distBar.height), new Color(0.22f, 0.88f, 0.56f, 0.94f));
            Outline(tex, distBar, new Color(0.34f, 0.96f, 0.62f, 0.80f), 1.5f);
            GUI.Label(distBar, "DISTILLATION: " + Mathf.RoundToInt(_distill01 * 100f) + "%", centerBold);

            // Tactile Bunsen Burner Heat Dial Slider at bottom
            Rect sliderTrack = new Rect(stage.x + 72f, stage.yMax - 52f, stage.width - 144f, 20f);
            HGrad(tex, sliderTrack, new Color(0.16f, 0.36f, 0.72f, 1f), new Color(0.98f, 0.38f, 0.14f, 1f), 12);
            Outline(tex, sliderTrack, new Color(0.80f, 0.86f, 0.92f, 0.75f), 1.5f);

            float knobX = sliderTrack.x + sliderTrack.width * _dial01;
            Rect knob = new Rect(knobX - 22f, sliderTrack.y - 11f, 44f, 42f);
            Rect sliderHit = new Rect(sliderTrack.x - 20f, sliderTrack.y - 18f, sliderTrack.width + 40f, 56f);
            bool hoverDial = sliderHit.Contains(mp) || knob.Contains(mp);
            Color dialGlowCol = Color.Lerp(new Color(0.24f, 0.86f, 1f, 1f), new Color(1f, 0.54f, 0.18f, 1f), _dial01);
            if (hoverDial && !_draggingDial)
            {
                SetHoverPill("DRAG HEAT DIAL", dialGlowCol);
            }
            if (hoverDial || _draggingDial)
            {
                Outline(tex, new Rect(sliderTrack.x - 2f, sliderTrack.y - 2f, sliderTrack.width + 4f, sliderTrack.height + 4f), dialGlowCol, 2f);
                Rect kGlow = new Rect(knob.x - 4f, knob.y - 4f, knob.width + 8f, knob.height + 8f);
                Box(tex, kGlow, new Color(dialGlowCol.r, dialGlowCol.g, dialGlowCol.b, 0.34f));
                Outline(tex, kGlow, dialGlowCol, 2f);
            }

            Box(tex, knob, _draggingDial || hoverDial ? new Color(1f, 0.84f, 0.34f, 1f) : new Color(0.86f, 0.88f, 0.92f, 1f));
            Outline(tex, knob, Color.white, 2f);
            GUI.Label(new Rect(stage.x, sliderTrack.y - 30f, stage.width, 22f),
                "BUNSEN HEAT DIAL: " + Mathf.RoundToInt(_dial01 * 100f) + "%   (DRAG SLIDER LEFT / RIGHT)", centerBold);

            if (e != null)
            {
                if (e.type == EventType.MouseDown && e.button == 0 && sliderHit.Contains(mp))
                {
                    _draggingDial = true;
                    _dial01 = Mathf.Clamp01((mp.x - sliderTrack.x) / sliderTrack.width);
                    e.Use();
                }
                else if (_draggingDial && (e.type == EventType.MouseDrag || e.type == EventType.MouseMove))
                {
                    _dial01 = Mathf.Clamp01((mp.x - sliderTrack.x) / sliderTrack.width);
                    e.Use();
                }
                else if (e.type == EventType.MouseUp && e.button == 0)
                {
                    _draggingDial = false;
                }
            }
        }

        // ================================================================== 8. BLOCKS
        // Drag 3 scoops of white powder into steel mold -> drag hydraulic press handle downward to crush into stamped brick
        private void DrawBlocks(Rect area, Texture2D tex, Texture2D circ, GUIStyle title, GUIStyle body, GUIStyle centerBold, GUIStyle small)
        {
            GUI.Label(new Rect(area.x, area.y + 2f, area.width, 28f), "PRESSED BLOCKS · SCOOP MOLD & PULL HYDRAULIC PRESS", title);
            string instr = _subStep == 0
                ? "Step 1: Drag 3 scoops of white powder from the bin into the Steel Mold! (" + _scoops + " / 3 Scoops)"
                : "Step 2: Drag the Hydraulic Press Handle straight downward to crush it into a stamped brick! (" + Mathf.RoundToInt(_press01 * 100f) + "%)";
            GUI.Label(new Rect(area.x, area.y + 30f, area.width, 22f), instr, body);

            Rect stage = new Rect(area.x, area.y + 56f, area.width, area.height - 60f);
            VGrad(tex, stage, new Color(0.08f, 0.08f, 0.10f, 1f), new Color(0.04f, 0.04f, 0.05f, 1f), 8);
            Outline(tex, stage, new Color(0.90f, 0.86f, 0.74f, 0.45f), 2f);

            Event e = Event.current;
            Vector2 mp = e != null ? e.mousePosition : Vector2.zero;

            // Center: Heavy Steel H-Frame Hydraulic Press + Steel Mold
            float cx = stage.x + stage.width * 0.52f;
            float frameW = 248f;
            float frameX = cx - frameW * 0.5f;
            float frameTop = stage.y + 24f;
            float frameBot = stage.yMax - 22f;

            // H-Frame Pillars, Top Beam, Anvil
            Box(tex, new Rect(frameX, frameTop, 22f, frameBot - frameTop), new Color(0.28f, 0.30f, 0.34f, 1f));
            Box(tex, new Rect(frameX + frameW - 22f, frameTop, 22f, frameBot - frameTop), new Color(0.28f, 0.30f, 0.34f, 1f));
            Box(tex, new Rect(frameX - 8f, frameTop, frameW + 16f, 26f), new Color(0.36f, 0.38f, 0.42f, 1f));
            Box(tex, new Rect(frameX - 8f, frameTop + 22f, frameW + 16f, 5f), new Color(0.96f, 0.72f, 0.16f, 1f));
            Box(tex, new Rect(frameX - 8f, frameBot - 22f, frameW + 16f, 22f), new Color(0.24f, 0.26f, 0.30f, 1f));

            // Steel Mold sitting on anvil
            float moldW = 160f;
            float moldH = 112f;
            Rect mold = new Rect(cx - moldW * 0.5f, frameBot - 22f - moldH, moldW, moldH);
            Rect moldDrop = new Rect(mold.x - 28f, mold.y - 44f, mold.width + 56f, mold.height + 54f);
            bool hoverMold = _draggingScoop && moldDrop.Contains(mp);

            Box(tex, mold, new Color(0.11f, 0.11f, 0.13f, 1f));
            Outline(tex, mold, hoverMold ? new Color(0.36f, 1f, 0.58f, 1f) : new Color(0.54f, 0.58f, 0.64f, 1f), hoverMold ? 3f : 2.5f);

            // Powder / Compressed Brick height inside mold
            float fillFrac = _subStep == 0 ? (_scoops / 3f) : Mathf.Lerp(1.0f, 0.44f, _press01);
            float brickH = (mold.height - 8f) * fillFrac;
            if (brickH > 1f)
            {
                Rect brickRect = new Rect(mold.x + 5f, mold.yMax - 4f - brickH, mold.width - 10f, brickH);
                Color bCol = Color.Lerp(new Color(0.96f, 0.95f, 0.92f, 1f), new Color(0.88f, 0.86f, 0.80f, 1f), _press01);
                Box(tex, brickRect, bCol);
                if (_subStep == 1 && _press01 > 0.65f)
                {
                    GUI.color = new Color(0.32f, 0.28f, 0.20f, Mathf.InverseLerp(0.65f, 0.95f, _press01));
                    GUI.Label(brickRect, "★ STAMPED ★", centerBold);
                    GUI.color = Color.white;
                }
            }

            // Heavy Steel Hydraulic Piston Ram descending as handle is dragged down
            float ramRestY = frameTop + 62f;
            float ramCrushY = mold.yMax - 4f - (mold.height - 8f) * 0.44f;
            float ramY = _subStep == 0 ? ramRestY : Mathf.Lerp(ramRestY, ramCrushY, _press01);
            HGrad(tex, new Rect(cx - 18f, frameTop + 26f, 36f, Mathf.Max(8f, ramY - (frameTop + 42f))),
                new Color(0.52f, 0.56f, 0.62f, 1f), new Color(0.84f, 0.88f, 0.94f, 1f), 6);
            Rect ramPlate = new Rect(mold.x + 2f, ramY - 18f, mold.width - 4f, 18f);
            Box(tex, ramPlate, new Color(0.92f, 0.70f, 0.20f, 1f));
            Outline(tex, ramPlate, Color.white, 1.5f);

            if (_subStep == 0)
            {
                // Left side: White Powder Bin + Draggable Metal Scoop
                Rect bin = new Rect(stage.x + 36f, frameBot - 134f, 170f, 112f);
                Box(tex, bin, new Color(0.18f, 0.20f, 0.24f, 1f));
                Outline(tex, bin, new Color(0.54f, 0.58f, 0.64f, 0.9f), 2f);
                // White powder mound
                Circle(circ, bin.x + bin.width * 0.5f, bin.y + 52f, 56f, new Color(0.96f, 0.96f, 0.94f, 0.96f));
                Box(tex, new Rect(bin.x + 6f, bin.y + 46f, bin.width - 12f, bin.height - 52f), new Color(0.94f, 0.94f, 0.92f, 1f));
                GUI.Label(new Rect(bin.x, bin.y - 26f, bin.width, 22f), "POWDER BIN (" + _scoops + "/3)", centerBold);

                if (hoverMold)
                {
                    GUI.Label(new Rect(mold.x, mold.y - 28f, mold.width, 22f), "▼ DROP SCOOP ▼", centerBold);
                }

                // Scoop graphic (either resting in bin or following cursor)
                Vector2 scoopCenter = _draggingScoop ? _scoopPos : new Vector2(bin.x + bin.width * 0.5f, bin.y + 42f);
                Rect scoopHit = new Rect(scoopCenter.x - 42f, scoopCenter.y - 32f, 84f, 64f);
                bool hoverScoop = !_draggingScoop && (scoopHit.Contains(mp) || bin.Contains(mp));
                if (hoverScoop)
                {
                    SetHoverPill("DRAG SCOOP TO MOLD", new Color(1f, 0.92f, 0.54f, 1f));
                    Outline(tex, new Rect(bin.x - 2f, bin.y - 2f, bin.width + 4f, bin.height + 4f), new Color(1f, 0.92f, 0.54f, 1f), 2.5f);
                    Circle(circ, scoopCenter.x + 12f, scoopCenter.y, 32f, new Color(1f, 0.94f, 0.62f, 0.34f));
                }
                Box(tex, new Rect(scoopCenter.x - 36f, scoopCenter.y - 6f, 44f, 12f), hoverScoop ? new Color(0.96f, 0.92f, 0.74f, 1f) : new Color(0.62f, 0.66f, 0.72f, 1f)); // Handle
                Circle(circ, scoopCenter.x + 16f, scoopCenter.y, 20f, hoverScoop ? Color.white : new Color(0.80f, 0.84f, 0.88f, 1f)); // Scoop bowl
                Circle(circ, scoopCenter.x + 16f, scoopCenter.y - 4f, 14f, Color.white); // Heaping white powder
                if (!_draggingScoop)
                {
                    GUI.Label(new Rect(bin.x, bin.y + 66f, bin.width, 24f), "DRAG SCOOP →", centerBold);
                }

                if (e != null)
                {
                    if (e.type == EventType.MouseDown && e.button == 0 && (scoopHit.Contains(mp) || bin.Contains(mp)))
                    {
                        _draggingScoop = true;
                        _scoopPos = mp;
                        e.Use();
                    }
                    else if (_draggingScoop && (e.type == EventType.MouseDrag || e.type == EventType.MouseMove))
                    {
                        _scoopPos = mp;
                        e.Use();
                    }
                    else if (e.type == EventType.MouseUp && e.button == 0 && _draggingScoop)
                    {
                        if (moldDrop.Contains(mp))
                        {
                            _scoops++;
                            SpawnBurst(cx, mold.y + 20f, 12, Color.white, 90f, 180f);
                            if (_scoops >= 3) _subStep = 1;
                        }
                        _draggingScoop = false;
                        e.Use();
                    }
                }
            }
            else
            {
                // Step 2: Vertical Hydraulic Press Handle on right side — drag downward!
                float trackX = frameX + frameW + 74f;
                float trackTop = frameTop + 34f;
                float trackH = frameBot - frameTop - 92f;
                Rect track = new Rect(trackX - 8f, trackTop, 16f, trackH);
                Box(tex, track, new Color(0.16f, 0.17f, 0.20f, 1f));
                Box(tex, new Rect(track.x, track.y, track.width, track.height * _press01), new Color(0.95f, 0.68f, 0.18f, 0.92f));
                Outline(tex, track, new Color(0.60f, 0.64f, 0.70f, 0.85f), 1.5f);

                float handleY = trackTop + trackH * _press01;
                Rect handle = new Rect(trackX - 44f, handleY - 18f, 88f, 36f);
                Rect handleHit = new Rect(handle.x - 16f, handle.y - 16f, handle.width + 32f, handle.height + 32f);
                bool hoverLever = handleHit.Contains(mp);
                if (hoverLever && !_draggingPressHandle)
                {
                    SetHoverPill("↓ PULL PRESS LEVER", new Color(1f, 0.74f, 0.22f, 1f));
                }
                if (hoverLever || _draggingPressHandle)
                {
                    Rect hGlow = new Rect(handle.x - 5f, handle.y - 5f, handle.width + 10f, handle.height + 10f);
                    Box(tex, hGlow, new Color(1f, 0.68f, 0.16f, 0.34f));
                    Outline(tex, hGlow, new Color(1f, 0.82f, 0.26f, 1f), 2.5f);
                }

                Box(tex, handle, _draggingPressHandle || hoverLever ? new Color(1f, 0.42f, 0.22f, 1f) : new Color(0.86f, 0.24f, 0.18f, 1f));
                Outline(tex, handle, new Color(1f, 0.86f, 0.34f, 1f), 2f);
                GUI.Label(handle, "PRESS ▼", centerBold);

                // PSI Readout on left side
                Rect psiBox = new Rect(stage.x + 36f, frameTop + 90f, 170f, 76f);
                Box(tex, psiBox, new Color(0.10f, 0.11f, 0.13f, 0.95f));
                Outline(tex, psiBox, new Color(0.95f, 0.72f, 0.20f, 0.85f), 1.5f);
                GUI.Label(new Rect(psiBox.x, psiBox.y + 10f, psiBox.width, 26f), Mathf.RoundToInt(_press01 * 4500f) + " PSI", centerBold);
                GUI.Label(new Rect(psiBox.x, psiBox.y + 42f, psiBox.width, 22f), "DRAG HANDLE DOWN", small);

                if (e != null)
                {
                    if (e.type == EventType.MouseDown && e.button == 0 && handleHit.Contains(mp))
                    {
                        _draggingPressHandle = true;
                        e.Use();
                    }
                    else if (_draggingPressHandle && (e.type == EventType.MouseDrag || e.type == EventType.MouseMove))
                    {
                        float nextP = Mathf.Clamp01((mp.y - trackTop) / trackH);
                        if (nextP > _press01) _press01 = nextP;
                        if (_press01 >= 0.96f)
                        {
                            SpawnBurst(cx, ramCrushY, 16, new Color(1f, 0.96f, 0.84f, 1f), 150f, 220f);
                            Complete(1.0f, "DENSE STAMPED BRICK");
                        }
                        e.Use();
                    }
                    else if (e.type == EventType.MouseUp && e.button == 0)
                    {
                        _draggingPressHandle = false;
                    }
                }
            }
        }

        // ================================================================== Particles & Drawing Helpers

        private void SpawnBurst(float x, float y, int count, Color col, float speed, float gravity)
        {
            int spawned = 0;
            for (int i = 0; i < MaxParticles && spawned < count; i++)
            {
                if (_particles[i].active) continue;
                float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float spd = UnityEngine.Random.Range(speed * 0.4f, speed);
                _particles[i] = new Particle
                {
                    active = true,
                    x = x,
                    y = y,
                    vx = Mathf.Cos(ang) * spd,
                    vy = Mathf.Sin(ang) * spd - speed * 0.35f,
                    gravity = gravity,
                    life = 0f,
                    maxLife = UnityEngine.Random.Range(0.28f, 0.62f),
                    size = UnityEngine.Random.Range(3f, 6f),
                    color = col
                };
                spawned++;
            }
        }

        private void TickParticles(float udt)
        {
            for (int i = 0; i < MaxParticles; i++)
            {
                if (!_particles[i].active) continue;
                _particles[i].life += udt;
                if (_particles[i].life >= _particles[i].maxLife)
                {
                    _particles[i].active = false;
                    continue;
                }
                _particles[i].vy += _particles[i].gravity * udt;
                _particles[i].x += _particles[i].vx * udt;
                _particles[i].y += _particles[i].vy * udt;
            }
        }

        private void DrawParticles(Texture2D tex, Texture2D circ)
        {
            for (int i = 0; i < MaxParticles; i++)
            {
                if (!_particles[i].active) continue;
                float a = 1f - (_particles[i].life / _particles[i].maxLife);
                Color c = new Color(_particles[i].color.r, _particles[i].color.g, _particles[i].color.b, _particles[i].color.a * a);
                Circle(circ != null ? circ : tex, _particles[i].x, _particles[i].y, _particles[i].size, c);
            }
        }

        private void Complete(float score, string rating)
        {
            _score01 = Mathf.Clamp01(score);
            _rating = rating;
            _completed = true;
        }

        private static void Box(Texture2D tex, Rect r, Color c)
        {
            if (r.width <= 0f || r.height <= 0f) return;
            GUI.color = c;
            GUI.DrawTexture(r, tex);
            GUI.color = Color.white;
        }

        private static void Outline(Texture2D tex, Rect r, Color c, float t)
        {
            Box(tex, new Rect(r.x, r.y, r.width, t), c);
            Box(tex, new Rect(r.x, r.yMax - t, r.width, t), c);
            Box(tex, new Rect(r.x, r.y, t, r.height), c);
            Box(tex, new Rect(r.xMax - t, r.y, t, r.height), c);
        }

        private static void Circle(Texture2D circ, float cx, float cy, float radius, Color c)
        {
            if (radius <= 0f) return;
            GUI.color = c;
            GUI.DrawTexture(new Rect(cx - radius, cy - radius, radius * 2f, radius * 2f), circ);
            GUI.color = Color.white;
        }

        private static void VGrad(Texture2D tex, Rect r, Color top, Color bot, int steps)
        {
            if (r.width <= 0f || r.height <= 0f) return;
            float sh = r.height / steps;
            for (int i = 0; i < steps; i++)
            {
                float t = (i + 0.5f) / steps;
                Box(tex, new Rect(r.x, r.y + i * sh, r.width, sh + 0.5f), Color.Lerp(top, bot, t));
            }
        }

        private static void HGrad(Texture2D tex, Rect r, Color left, Color right, int steps)
        {
            if (r.width <= 0f || r.height <= 0f) return;
            float sw = r.width / steps;
            for (int i = 0; i < steps; i++)
            {
                float t = (i + 0.5f) / steps;
                Box(tex, new Rect(r.x + i * sw, r.y, sw + 0.5f, r.height), Color.Lerp(left, right, t));
            }
        }

        private static string Normalize(string id)
        {
            string s = (id ?? "").Trim().ToLowerInvariant();
            if (s.Contains("pack")) return "packs";
            if (s.Contains("herb") || s.Contains("bud") || s.Contains("green")) return "herb";
            if (s.Contains("pod") || s.Contains("vape")) return "pods";
            if (s.Contains("part")) return "parts";
            if (s.Contains("cap") || s.Contains("shroom")) return "caps";
            if (s.Contains("elixir")) return "elixir";
            if (s.Contains("block")) return "blocks";
            return "bourbon";
        }
    }
}
