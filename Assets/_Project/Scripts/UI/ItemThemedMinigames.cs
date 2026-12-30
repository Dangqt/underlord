using System;
using UnityEngine;

namespace Underlord.UI
{
    /// <summary>
    /// 8 genuinely distinct, hands-on, mouse-and-keyboard interactive minigames matching each
    /// product's real physical process (Phase 2 MAKE inside ScheduleCraftingWorkbench):
    ///   1. packs   : Stash 5 collectible cards into the open foil bag, then drag the heat-sealer across the top!
    ///   2. bourbon : Pour amber whiskey into the bottle to the neck line, then hammer the cork down 3 times!
    ///   3. herb    : Snip 6 protruding dry sugar leaves off the emerald bud without clipping the core!
    ///   4. pods    : Push the syringe plunger to inject juice into the pod tank, then snap the mouthpiece cap!
    ///   5. parts   : Unbolt 4 rusted hex lug nuts off the steel engine hub with sparks!
    ///   6. caps    : Mist the substrate tray until mushrooms sprout, then pluck 5 glowing caps!
    ///   7. elixir  : Regulate the Bunsen burner flame to hold temp in the blue condensation zone!
    ///   8. blocks  : Scoop 3x powder into the steel mold, then pump the hydraulic press lever 5 times!
    /// </summary>
    internal sealed class ItemThemedMinigames
    {
        private string _productId = "bourbon";
        private bool _completed;
        private float _score01 = 1f;
        private string _rating = "PERFECT PREP";
        private float _mistakes;

        // Shared sub-step counter (0 = first physical step, 1 = second physical step)
        private int _subStep;
        private float _progress01;
        private bool _holdingAction;

        // Packs: 5 cards -> bag -> drag heat-seal
        private readonly bool[] _cardStashed = new bool[5];
        private int _draggingCard = -1;
        private float _seal01;
        private static readonly string[] CardNames = { "FIRE\nDRAGON", "HOLO\nCROWN", "CYBER\nKNIGHT", "SHADOW\nWOLF", "GOLD\nACE" };
        private static readonly Color[] CardColors =
        {
            new Color(0.86f, 0.28f, 0.20f, 1f),
            new Color(0.96f, 0.78f, 0.24f, 1f),
            new Color(0.22f, 0.78f, 0.94f, 1f),
            new Color(0.56f, 0.30f, 0.86f, 1f),
            new Color(0.94f, 0.64f, 0.18f, 1f)
        };

        // Bourbon: pour level + 3 cork taps
        private float _pour01;
        private bool _pourStarted;
        private int _corkTaps;

        // Herb: 6 protruding sugar leaves around central bud
        private readonly bool[] _leafSnipped = new bool[6];

        // Pods: syringe inject + cap snap
        private float _podFill01;
        private bool _podStarted;

        // Parts: 4 rusted bolts (each needs 3 clicks)
        private readonly int[] _boltClicks = new int[4];

        // Caps: mist humidity -> 5 glowing mushrooms to pluck
        private int _mistClicks;
        private readonly bool[] _capPlucked = new bool[5];

        // Elixir: burner temperature balance -> distillation 0..1
        private float _temp01;
        private float _distill01;

        // Blocks: 3 scoops -> 5 hydraulic press pumps
        private int _scoops;
        private int _pressPumps;

        public bool IsCompleted { get { return _completed; } }
        public float Score01 { get { return _score01; } }
        public string Rating { get { return _rating; } }

        public void Begin(string productId)
        {
            _productId = Normalize(productId);
            _completed = false;
            _score01 = 1f;
            _rating = "PERFECT PREP";
            _mistakes = 0f;
            _subStep = 0;
            _progress01 = 0f;
            _holdingAction = false;

            for (int i = 0; i < _cardStashed.Length; i++) _cardStashed[i] = false;
            _draggingCard = -1;
            _seal01 = 0f;

            _pour01 = 0f;
            _pourStarted = false;
            _corkTaps = 0;

            for (int i = 0; i < _leafSnipped.Length; i++) _leafSnipped[i] = false;

            _podFill01 = 0f;
            _podStarted = false;

            for (int i = 0; i < _boltClicks.Length; i++) _boltClicks[i] = 0;

            _mistClicks = 0;
            for (int i = 0; i < _capPlucked.Length; i++) _capPlucked[i] = false;

            _temp01 = 0.25f;
            _distill01 = 0f;

            _scoops = 0;
            _pressPumps = 0;
        }

        public void Tick(float udt)
        {
            if (_completed) return;

            if (_productId == "bourbon" && _subStep == 0)
            {
                bool held = Input.GetKey(KeyCode.Space) || _holdingAction;
                if (held)
                {
                    _pourStarted = true;
                    _pour01 = Mathf.Min(1f, _pour01 + 0.52f * udt);
                    if (_pour01 >= 1f) FinishBourbonPour();
                }
                else if (_pourStarted)
                {
                    FinishBourbonPour();
                }
            }
            else if (_productId == "pods" && _subStep == 0)
            {
                bool held = Input.GetKey(KeyCode.Space) || _holdingAction;
                if (held)
                {
                    _podStarted = true;
                    _podFill01 = Mathf.Min(1f, _podFill01 + 0.52f * udt);
                    if (_podFill01 >= 1f) FinishPodInject();
                }
                else if (_podStarted)
                {
                    FinishPodInject();
                }
            }
            else if (_productId == "packs" && _subStep == 1)
            {
                if (Input.GetKey(KeyCode.Space) || _holdingAction)
                {
                    _seal01 = Mathf.Min(1f, _seal01 + 0.85f * udt);
                    if (_seal01 >= 1f) Complete(1.0f, "AIRTIGHT HOLO SEAL");
                }
            }
            else if (_productId == "elixir")
            {
                bool heating = Input.GetKey(KeyCode.Space) || _holdingAction;
                _temp01 += (heating ? 0.58f : -0.34f) * udt;
                _temp01 = Mathf.Clamp01(_temp01);
                if (_temp01 >= 0.48f && _temp01 <= 0.78f)
                {
                    _distill01 += 0.36f * udt;
                    if (_distill01 >= 1f) Complete(Mathf.Clamp01(1f - _mistakes * 0.12f), "PURE CONDENSATION");
                }
                else if (_temp01 > 0.90f)
                {
                    _mistakes += udt * 0.5f;
                }
            }
            else if (_productId == "blocks" && _subStep == 1 && Input.GetKeyDown(KeyCode.Space))
            {
                PumpHydraulicPress();
            }
            else if (_productId == "bourbon" && _subStep == 1 && Input.GetKeyDown(KeyCode.Space))
            {
                TapCork();
            }
            else if (_productId == "caps" && _subStep == 0 && Input.GetKeyDown(KeyCode.Space))
            {
                MistTray();
            }

            if (!Input.GetMouseButton(0))
            {
                _holdingAction = false;
                _draggingCard = -1;
            }
        }

        public void Draw(Rect area, Texture2D whiteTex, GUIStyle titleStyle, GUIStyle bodyStyle, GUIStyle centerBold, GUIStyle smallStyle)
        {
            switch (_productId)
            {
                case "packs": DrawPacks(area, whiteTex, titleStyle, bodyStyle, centerBold, smallStyle); break;
                case "bourbon": DrawBourbon(area, whiteTex, titleStyle, bodyStyle, centerBold, smallStyle); break;
                case "herb": DrawHerb(area, whiteTex, titleStyle, bodyStyle, centerBold, smallStyle); break;
                case "pods": DrawPods(area, whiteTex, titleStyle, bodyStyle, centerBold, smallStyle); break;
                case "parts": DrawParts(area, whiteTex, titleStyle, bodyStyle, centerBold, smallStyle); break;
                case "caps": DrawCaps(area, whiteTex, titleStyle, bodyStyle, centerBold, smallStyle); break;
                case "elixir": DrawElixir(area, whiteTex, titleStyle, bodyStyle, centerBold, smallStyle); break;
                case "blocks": DrawBlocks(area, whiteTex, titleStyle, bodyStyle, centerBold, smallStyle); break;
                default: DrawBourbon(area, whiteTex, titleStyle, bodyStyle, centerBold, smallStyle); break;
            }
        }

        // ------------------------------------------------------------------ 1. PACKS: STASH CARDS INTO BAG & SEAL

        private void DrawPacks(Rect area, Texture2D tex, GUIStyle title, GUIStyle body, GUIStyle centerBold, GUIStyle small)
        {
            int stashedCount = 0;
            for (int i = 0; i < 5; i++) if (_cardStashed[i]) stashedCount++;

            GUI.Label(new Rect(area.x, area.y + 4f, area.width, 28f), "PACK BUNDLES · STASH CARDS INTO BAG & HEAT-SEAL", title);
            string instr = _subStep == 0
                ? "Step 1: Click or Drag all 5 cards into the open Foil Booster Bag (" + stashedCount + " / 5)"
                : "Step 2: Drag across the top crimp bar (or hold [SPACE]) to heat-seal the foil bag!";
            GUI.Label(new Rect(area.x, area.y + 34f, area.width, 22f), instr, body);

            // Right side: Open Foil Booster Bag
            Rect bagRect = new Rect(area.x + area.width - 250f, area.y + 82f, 210f, 250f);
            Box(tex, new Rect(bagRect.x - 3f, bagRect.y - 3f, bagRect.width + 6f, bagRect.height + 6f), new Color(0.95f, 0.78f, 0.30f, 0.90f));
            Box(tex, bagRect, new Color(0.14f, 0.16f, 0.22f, 0.98f));
            // Foil top lip
            Rect lipRect = new Rect(bagRect.x, bagRect.y, bagRect.width, 28f);
            Box(tex, lipRect, _subStep == 1 ? new Color(0.88f, 0.72f, 0.24f, 0.95f) : new Color(0.28f, 0.32f, 0.40f, 0.95f));
            GUI.Label(lipRect, _subStep == 1 ? "HEAT-SEAL LIP (" + Mathf.RoundToInt(_seal01 * 100f) + "%)" : "OPEN FOIL BAG", centerBold);

            // Cards visibly stacked inside the bag
            for (int i = 0; i < stashedCount; i++)
            {
                Rect innerCard = new Rect(bagRect.x + 26f + i * 5f, bagRect.y + 44f + i * 6f, 130f, 165f);
                Box(tex, innerCard, CardColors[i]);
                Box(tex, new Rect(innerCard.x + 6f, innerCard.y + 6f, innerCard.width - 12f, innerCard.height - 12f), new Color(0.12f, 0.10f, 0.16f, 0.75f));
            }
            GUI.Label(new Rect(bagRect.x, bagRect.y + bagRect.height - 28f, bagRect.width, 24f), "CARDS IN BAG: " + stashedCount + " / 5", centerBold);

            if (_subStep == 0)
            {
                // Left side: 5 loose collectible cards on the table
                Event e = Event.current;
                for (int i = 0; i < 5; i++)
                {
                    if (_cardStashed[i]) continue;
                    int col = i % 3;
                    int row = i / 3;
                    Rect cr = new Rect(area.x + 24f + col * 142f, area.y + 78f + row * 142f, 122f, 128f);
                    if (_draggingCard == i)
                    {
                        cr = new Rect(e.mousePosition.x - 61f, e.mousePosition.y - 64f, 122f, 128f);
                    }

                    Box(tex, new Rect(cr.x - 2f, cr.y - 2f, cr.width + 4f, cr.height + 4f), new Color(1f, 0.92f, 0.60f, 0.9f));
                    Box(tex, cr, CardColors[i]);
                    Box(tex, new Rect(cr.x + 8f, cr.y + 8f, cr.width - 16f, cr.height - 16f), new Color(0.08f, 0.08f, 0.12f, 0.72f));
                    GUI.Label(cr, CardNames[i] + "\n[Click/Drag]", centerBold);

                    if (e.type == EventType.MouseDown && e.button == 0 && cr.Contains(e.mousePosition))
                    {
                        _draggingCard = i;
                        e.Use();
                    }
                    else if (e.type == EventType.MouseUp && e.button == 0 && _draggingCard == i)
                    {
                        // Dropping onto the bag OR quick-clicking stashes the card cleanly into the bag!
                        _cardStashed[i] = true;
                        _draggingCard = -1;
                        e.Use();
                    }
                }

                // Recompute count
                int nowCount = 0;
                for (int i = 0; i < 5; i++) if (_cardStashed[i]) nowCount++;
                if (nowCount >= 5) _subStep = 1;
            }
            else
            {
                // Step 2: Heat-sealer bar across the bag lip
                Rect sealTrack = new Rect(area.x + 30f, area.y + 150f, area.width - 310f, 54f);
                Box(tex, sealTrack, new Color(0.16f, 0.14f, 0.14f, 1f));
                Box(tex, new Rect(sealTrack.x, sealTrack.y, sealTrack.width * _seal01, sealTrack.height), new Color(1f, 0.56f, 0.18f, 0.92f));
                // Glowing crimp head on the bag lip too
                Box(tex, new Rect(lipRect.x, lipRect.y + 24f, lipRect.width * _seal01, 6f), new Color(1f, 0.44f, 0.12f, 1f));

                if (GUI.RepeatButton(sealTrack, "HOLD CLICK OR DRAG HERE / [SPACE] TO HEAT-SEAL (" + Mathf.RoundToInt(_seal01 * 100f) + "%)", centerBold))
                {
                    _holdingAction = true;
                }
                Event e = Event.current;
                if ((e.type == EventType.MouseDrag || e.type == EventType.MouseDown) && sealTrack.Contains(e.mousePosition))
                {
                    float dragPct = Mathf.Clamp01((e.mousePosition.x - sealTrack.x) / sealTrack.width);
                    if (dragPct > _seal01) _seal01 = dragPct;
                    if (_seal01 >= 0.96f) Complete(1.0f, "AIRTIGHT HOLO SEAL");
                }
            }
        }

        // ------------------------------------------------------------------ 2. BOURBON: POUR TO NECK & HAMMER CORK 3x

        private void DrawBourbon(Rect area, Texture2D tex, GUIStyle title, GUIStyle body, GUIStyle centerBold, GUIStyle small)
        {
            GUI.Label(new Rect(area.x, area.y + 4f, area.width, 28f), "BOURBON · POUR WHISKEY TO NECK LINE & CORK BOTTLE", title);
            string instr = _subStep == 0
                ? "Step 1: Hold [SPACE] or the Pour button to fill amber whiskey into the green neck line!"
                : "Step 2: Click the wooden cork (or tap [SPACE]) 3 times to seal the bottle tight! (" + _corkTaps + "/3)";
            GUI.Label(new Rect(area.x, area.y + 34f, area.width, 22f), instr, body);

            float cx = area.x + area.width * 0.5f;
            // Bottle glass outline
            Rect bottle = new Rect(cx - 75f, area.y + 110f, 150f, 215f);
            Rect neck = new Rect(cx - 28f, area.y + 72f, 56f, 40f);
            Box(tex, new Rect(bottle.x - 4f, bottle.y - 4f, bottle.width + 8f, bottle.height + 8f), new Color(0.75f, 0.68f, 0.56f, 0.85f));
            Box(tex, bottle, new Color(0.11f, 0.09f, 0.08f, 0.98f));
            Box(tex, neck, new Color(0.18f, 0.15f, 0.13f, 0.95f));

            // Green target fill band
            float bandTop = bottle.y + bottle.height * (1f - 0.84f);
            float bandH = bottle.height * (0.84f - 0.62f);
            Box(tex, new Rect(bottle.x, bandTop, bottle.width, bandH), new Color(0.24f, 0.78f, 0.44f, 0.38f));

            // Amber whiskey fill
            float fillH = bottle.height * Mathf.Clamp01(_pour01);
            Color liqCol = _pour01 > 0.86f ? new Color(0.92f, 0.28f, 0.22f, 0.92f) : new Color(0.84f, 0.46f, 0.12f, 0.92f);
            Box(tex, new Rect(bottle.x + 3f, bottle.y + bottle.height - fillH, bottle.width - 6f, fillH), liqCol);

            if (_subStep == 0)
            {
                if (_holdingAction || Input.GetKey(KeyCode.Space))
                    Box(tex, new Rect(cx - 5f, area.y + 56f, 10f, bottle.y + bottle.height - fillH - (area.y + 56f)), new Color(0.94f, 0.60f, 0.18f, 0.95f));

                Rect pourBtn = new Rect(cx - 140f, area.y + 338f, 280f, 44f);
                Box(tex, pourBtn, new Color(0.86f, 0.52f, 0.16f, 0.95f));
                if (GUI.RepeatButton(pourBtn, "HOLD CLICK OR [SPACE] TO POUR (" + Mathf.RoundToInt(_pour01 * 100f) + "%)", centerBold))
                    _holdingAction = true;
            }
            else
            {
                float corkY = area.y + 38f + _corkTaps * 11f;
                Rect cork = new Rect(cx - 24f, corkY, 48f, 32f);
                Box(tex, cork, new Color(0.76f, 0.54f, 0.30f, 1f));
                if (GUI.Button(new Rect(cx - 140f, area.y + 338f, 280f, 44f), "HAMMER CORK IN! (" + _corkTaps + " / 3) [SPACE]", centerBold)
                    || GUI.Button(cork, "", GUIStyle.none))
                {
                    TapCork();
                }
            }
        }

        private void FinishBourbonPour()
        {
            if (_pour01 >= 0.62f && _pour01 <= 0.84f) _score01 = 1.0f;
            else if (_pour01 >= 0.48f && _pour01 <= 0.92f) _score01 = 0.78f;
            else _score01 = 0.42f;
            _holdingAction = false;
            _subStep = 1;
        }

        private void TapCork()
        {
            _corkTaps++;
            if (_corkTaps >= 3) Complete(_score01, _score01 >= 0.95f ? "PERFECT POUR & CORK" : "CLEAN BOTTLE");
        }

        // ------------------------------------------------------------------ 3. HERB: SNIP 6 SUGAR LEAVES OFF THE BUD

        private void DrawHerb(Rect area, Texture2D tex, GUIStyle title, GUIStyle body, GUIStyle centerBold, GUIStyle small)
        {
            int snipped = 0;
            for (int i = 0; i < 6; i++) if (_leafSnipped[i]) snipped++;

            GUI.Label(new Rect(area.x, area.y + 4f, area.width, 28f), "HEARTLAND GREEN · MANICURE & SNIP SUGAR LEAVES", title);
            GUI.Label(new Rect(area.x, area.y + 34f, area.width, 22f),
                "Click all 6 protruding yellow-green sugar leaves to snip them off the emerald bud! (" + snipped + " / 6)", body);

            float cx = area.x + area.width * 0.5f;
            float cy = area.y + 215f;

            // Central emerald cannabis bud (avoid clipping!)
            Rect bud = new Rect(cx - 72f, cy - 84f, 144f, 168f);
            Box(tex, bud, new Color(0.16f, 0.54f, 0.22f, 1f));
            Box(tex, new Rect(cx - 52f, cy - 64f, 104f, 128f), new Color(0.24f, 0.68f, 0.28f, 1f));
            Box(tex, new Rect(cx - 26f, cy - 34f, 52f, 68f), new Color(0.76f, 0.80f, 0.28f, 0.85f));
            GUI.Label(bud, "PRIME\nBUD", centerBold);

            // 6 protruding sugar leaves around the bud
            Vector2[] offsets =
            {
                new Vector2(-132f, -72f), new Vector2(74f, -72f),
                new Vector2(-148f, -14f), new Vector2(90f, -14f),
                new Vector2(-128f,  46f), new Vector2(70f,  46f)
            };
            for (int i = 0; i < 6; i++)
            {
                if (_leafSnipped[i]) continue;
                Rect lr = new Rect(cx + offsets[i].x, cy + offsets[i].y, 62f, 36f);
                Box(tex, new Rect(lr.x - 2f, lr.y - 2f, lr.width + 4f, lr.height + 4f), new Color(1f, 0.86f, 0.34f, 0.9f));
                Box(tex, lr, new Color(0.66f, 0.74f, 0.22f, 1f));
                if (GUI.Button(lr, "SNIP", centerBold))
                {
                    _leafSnipped[i] = true;
                    int done = 0;
                    for (int k = 0; k < 6; k++) if (_leafSnipped[k]) done++;
                    if (done >= 6) Complete(Mathf.Clamp01(1f - _mistakes * 0.15f), "CLEAN MANICURE");
                }
            }
        }

        // ------------------------------------------------------------------ 4. PODS: SYRINGE INJECT & SNAP CAP

        private void DrawPods(Rect area, Texture2D tex, GUIStyle title, GUIStyle body, GUIStyle centerBold, GUIStyle small)
        {
            GUI.Label(new Rect(area.x, area.y + 4f, area.width, 28f), "VAPE PODS · SYRINGE FILL & SNAP MOUTHPIECE", title);
            string instr = _subStep == 0
                ? "Step 1: Hold [SPACE] or press the Syringe Plunger to inject e-liquid to the coil line!"
                : "Step 2: Click the Black Mouthpiece Cap to snap it shut onto the filled pod!";
            GUI.Label(new Rect(area.x, area.y + 34f, area.width, 22f), instr, body);

            float cx = area.x + area.width * 0.5f;
            Rect tank = new Rect(cx - 56f, area.y + 135f, 112f, 180f);
            Box(tex, new Rect(tank.x - 4f, tank.y - 4f, tank.width + 8f, tank.height + 8f), new Color(0.75f, 0.82f, 0.88f, 0.9f));
            Box(tex, tank, new Color(0.08f, 0.10f, 0.14f, 0.98f));

            // Green fill zone + center coil chimney
            Box(tex, new Rect(tank.x, tank.y + tank.height * 0.16f, tank.width, tank.height * 0.22f), new Color(0.24f, 0.82f, 0.48f, 0.38f));
            float jh = tank.height * Mathf.Clamp01(_podFill01);
            Box(tex, new Rect(tank.x + 3f, tank.y + tank.height - jh, tank.width - 6f, jh), new Color(0.20f, 0.86f, 0.98f, 0.90f));
            Box(tex, new Rect(cx - 10f, tank.y + 10f, 20f, tank.height - 14f), new Color(0.72f, 0.76f, 0.82f, 0.95f));

            if (_subStep == 0)
            {
                Rect plunger = new Rect(cx - 135f, area.y + 332f, 270f, 44f);
                Box(tex, plunger, new Color(0.20f, 0.76f, 0.94f, 0.95f));
                if (GUI.RepeatButton(plunger, "HOLD SYRINGE / [SPACE] TO INJECT (" + Mathf.RoundToInt(_podFill01 * 100f) + "%)", centerBold))
                    _holdingAction = true;
            }
            else
            {
                Rect cap = new Rect(cx - 60f, area.y + 72f, 120f, 44f);
                Box(tex, cap, new Color(0.14f, 0.14f, 0.18f, 1f));
                if (GUI.Button(cap, "SNAP CAP", centerBold)
                    || GUI.Button(new Rect(cx - 135f, area.y + 332f, 270f, 44f), "CLICK TO SNAP MOUTHPIECE!", centerBold))
                {
                    Complete(_score01, _score01 >= 0.95f ? "PERFECT POD FILL" : "FILLED POD");
                }
            }
        }

        private void FinishPodInject()
        {
            if (_podFill01 >= 0.62f && _podFill01 <= 0.84f) _score01 = 1.0f;
            else if (_podFill01 >= 0.48f && _podFill01 <= 0.92f) _score01 = 0.78f;
            else _score01 = 0.45f;
            _holdingAction = false;
            _subStep = 1;
        }

        // ------------------------------------------------------------------ 5. PARTS: UNBOLT 4 RUSTED LUG NUTS

        private void DrawParts(Rect area, Texture2D tex, GUIStyle title, GUIStyle body, GUIStyle centerBold, GUIStyle small)
        {
            int doneBolts = 0;
            for (int i = 0; i < 4; i++) if (_boltClicks[i] >= 3) doneBolts++;

            GUI.Label(new Rect(area.x, area.y + 4f, area.width, 28f), "CHOP SHOP · UNBOLT 4 RUSTED LUG NUTS", title);
            GUI.Label(new Rect(area.x, area.y + 34f, area.width, 22f),
                "Click each rusted bolt 3 times to wrench it loose and strip the engine part! (" + doneBolts + " / 4 Bolts)", body);

            float cx = area.x + area.width * 0.5f;
            float cy = area.y + 215f;
            Rect hub = new Rect(cx - 140f, cy - 115f, 280f, 230f);
            Box(tex, hub, new Color(0.28f, 0.30f, 0.34f, 1f));
            Box(tex, new Rect(cx - 56f, cy - 56f, 112f, 112f), new Color(0.16f, 0.17f, 0.20f, 1f));
            GUI.Label(hub, "TURBO HUB", centerBold);

            Vector2[] bpos =
            {
                new Vector2(-106f, -84f), new Vector2(46f, -84f),
                new Vector2(-106f,  26f), new Vector2(46f,  26f)
            };
            for (int i = 0; i < 4; i++)
            {
                if (_boltClicks[i] >= 3) continue;
                Rect br = new Rect(cx + bpos[i].x, cy + bpos[i].y, 64f, 60f);
                Color rust = Color.Lerp(new Color(0.54f, 0.26f, 0.14f, 1f), new Color(1f, 0.68f, 0.20f, 1f), _boltClicks[i] / 2f);
                Box(tex, br, rust);
                if (GUI.Button(br, "BOLT\n" + _boltClicks[i] + "/3", centerBold))
                {
                    _boltClicks[i]++;
                    int total = 0;
                    for (int k = 0; k < 4; k++) if (_boltClicks[k] >= 3) total++;
                    if (total >= 4) Complete(1.0f, "CLEAN STRIP");
                }
            }
        }

        // ------------------------------------------------------------------ 6. CAPS: MIST TRAY & PLUCK 5 GLOWING CAPS

        private void DrawCaps(Rect area, Texture2D tex, GUIStyle title, GUIStyle body, GUIStyle centerBold, GUIStyle small)
        {
            int plucked = 0;
            for (int i = 0; i < 5; i++) if (_capPlucked[i]) plucked++;

            GUI.Label(new Rect(area.x, area.y + 4f, area.width, 28f), "SHROOM CAPS · MIST SUBSTRATE & PLUCK GLOWING CAPS", title);
            string instr = _subStep == 0
                ? "Step 1: Click MIST TRAY (or [SPACE]) 4 times to reach 100% humidity & fruit the caps! (" + (_mistClicks * 25) + "%)"
                : "Step 2: Click all 5 glowing cyan/violet mushrooms to pluck them into the jar! (" + plucked + " / 5)";
            GUI.Label(new Rect(area.x, area.y + 34f, area.width, 22f), instr, body);

            Rect tray = new Rect(area.x + 50f, area.y + 160f, area.width - 100f, 130f);
            Box(tex, tray, new Color(0.14f, 0.11f, 0.10f, 1f));

            if (_subStep == 0)
            {
                Box(tex, new Rect(tray.x, tray.y, tray.width * (_mistClicks / 4f), 14f), new Color(0.28f, 0.88f, 0.96f, 0.85f));
                Rect mistBtn = new Rect(area.x + area.width * 0.5f - 135f, area.y + 318f, 270f, 44f);
                Box(tex, mistBtn, new Color(0.24f, 0.72f, 0.88f, 0.95f));
                if (GUI.Button(mistBtn, "MIST SUBSTRATE (" + _mistClicks + " / 4) [SPACE]", centerBold))
                    MistTray();
            }
            else
            {
                float spacing = (tray.width - 80f) / 5f;
                for (int i = 0; i < 5; i++)
                {
                    if (_capPlucked[i]) continue;
                    float mx = tray.x + 40f + i * spacing;
                    Rect capRect = new Rect(mx, tray.y - 34f, 74f, 84f);
                    Box(tex, new Rect(mx + 28f, tray.y + 8f, 18f, 42f), new Color(0.86f, 0.84f, 0.80f, 1f));
                    Box(tex, new Rect(mx + 6f, tray.y - 24f, 62f, 36f), (i % 2 == 0) ? new Color(0.24f, 0.90f, 0.98f, 1f) : new Color(0.76f, 0.36f, 1f, 1f));
                    if (GUI.Button(capRect, "PLUCK", centerBold))
                    {
                        _capPlucked[i] = true;
                        int done = 0;
                        for (int k = 0; k < 5; k++) if (_capPlucked[k]) done++;
                        if (done >= 5) Complete(1.0f, "PRIME FLUSH");
                    }
                }
            }
        }

        private void MistTray()
        {
            _mistClicks++;
            if (_mistClicks >= 4) _subStep = 1;
        }

        // ------------------------------------------------------------------ 7. ELIXIR: REGULATE BUNSEN BURNER FLAME

        private void DrawElixir(Rect area, Texture2D tex, GUIStyle title, GUIStyle body, GUIStyle centerBold, GUIStyle small)
        {
            GUI.Label(new Rect(area.x, area.y + 4f, area.width, 28f), "LAB ELIXIR · REGULATE BUNSEN BURNER TEMPERATURE", title);
            GUI.Label(new Rect(area.x, area.y + 34f, area.width, 22f),
                "Pulse [SPACE] or HOLD BURNER to keep the temp inside the BLUE condensation zone until distillation hits 100%!", body);

            // Temp gauge
            Rect tempTrack = new Rect(area.x + 60f, area.y + 115f, area.width - 120f, 46f);
            Box(tex, tempTrack, new Color(0.14f, 0.14f, 0.18f, 1f));
            Box(tex, new Rect(tempTrack.x + tempTrack.width * 0.48f, tempTrack.y, tempTrack.width * 0.30f, tempTrack.height), new Color(0.20f, 0.72f, 1f, 0.45f));
            float tx = tempTrack.x + tempTrack.width * _temp01 - 5f;
            Box(tex, new Rect(tx, tempTrack.y - 6f, 10f, tempTrack.height + 12f), _temp01 > 0.80f ? Color.red : Color.white);

            // Distillation progress bar
            Rect distTrack = new Rect(area.x + 60f, area.y + 195f, area.width - 120f, 34f);
            Box(tex, distTrack, new Color(0.12f, 0.12f, 0.14f, 1f));
            Box(tex, new Rect(distTrack.x, distTrack.y, distTrack.width * Mathf.Clamp01(_distill01), distTrack.height), new Color(0.24f, 0.88f, 0.56f, 0.92f));
            GUI.Label(distTrack, "CONDENSATION: " + Mathf.RoundToInt(_distill01 * 100f) + "%", centerBold);

            Rect burnBtn = new Rect(area.x + area.width * 0.5f - 140f, area.y + 270f, 280f, 50f);
            Box(tex, burnBtn, new Color(0.94f, 0.48f, 0.16f, 0.95f));
            if (GUI.RepeatButton(burnBtn, "HOLD FLAME / [SPACE] TO HEAT", centerBold))
                _holdingAction = true;
        }

        // ------------------------------------------------------------------ 8. BLOCKS: SCOOP 3x & PUMP HYDRAULIC PRESS 5x

        private void DrawBlocks(Rect area, Texture2D tex, GUIStyle title, GUIStyle body, GUIStyle centerBold, GUIStyle small)
        {
            GUI.Label(new Rect(area.x, area.y + 4f, area.width, 28f), "PRESSED BLOCKS · SCOOP MOLD & CRANK HYDRAULIC PRESS", title);
            string instr = _subStep == 0
                ? "Step 1: Click SCOOP POWDER 3 times to pack the steel press mold! (" + _scoops + " / 3)"
                : "Step 2: Click PUMP PRESS (or tap [SPACE]) 5 times to crush it into a dense brick! (" + _pressPumps + " / 5)";
            GUI.Label(new Rect(area.x, area.y + 34f, area.width, 22f), instr, body);

            float cx = area.x + area.width * 0.5f;
            Rect mold = new Rect(cx - 110f, area.y + 185f, 220f, 110f);
            Box(tex, new Rect(mold.x - 6f, mold.y - 6f, mold.width + 12f, mold.height + 12f), new Color(0.45f, 0.48f, 0.52f, 1f));
            Box(tex, mold, new Color(0.12f, 0.12f, 0.14f, 1f));

            // Powder / compressed brick height
            float fillFrac = _subStep == 0 ? (_scoops / 3f) : Mathf.Lerp(1f, 0.48f, _pressPumps / 5f);
            float bh = mold.height * fillFrac;
            Box(tex, new Rect(mold.x + 6f, mold.y + mold.height - bh, mold.width - 12f, bh), new Color(0.94f, 0.92f, 0.86f, 1f));

            // Steel hydraulic piston descending from top
            float ramBottom = mold.y + mold.height - bh;
            if (_subStep == 1)
            {
                Box(tex, new Rect(cx - 16f, area.y + 72f, 32f, ramBottom - (area.y + 72f)), new Color(0.68f, 0.72f, 0.78f, 1f));
                Box(tex, new Rect(mold.x + 4f, ramBottom - 18f, mold.width - 8f, 18f), new Color(0.92f, 0.70f, 0.22f, 1f));
            }

            Rect actBtn = new Rect(cx - 140f, area.y + 322f, 280f, 46f);
            Box(tex, actBtn, _subStep == 0 ? new Color(0.32f, 0.66f, 0.88f, 0.95f) : new Color(0.92f, 0.64f, 0.18f, 0.95f));
            if (_subStep == 0)
            {
                if (GUI.Button(actBtn, "SCOOP INTO MOLD (" + _scoops + " / 3)", centerBold))
                {
                    _scoops++;
                    if (_scoops >= 3) _subStep = 1;
                }
            }
            else
            {
                if (GUI.Button(actBtn, "PUMP HYDRAULIC PRESS (" + _pressPumps + " / 5) [SPACE]", centerBold))
                    PumpHydraulicPress();
            }
        }

        private void PumpHydraulicPress()
        {
            _pressPumps++;
            if (_pressPumps >= 5) Complete(1.0f, "DENSE STAMPED BRICK");
        }

        private void Complete(float score, string rating)
        {
            _score01 = Mathf.Clamp01(score);
            _rating = rating;
            _completed = true;
        }

        private static void Box(Texture2D tex, Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, tex);
            GUI.color = Color.white;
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
