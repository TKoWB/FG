using FG.Sim;
using UnityEngine;

namespace FG.Presentation
{
    public sealed class TrainingStageView : MonoBehaviour
    {
        private Camera stageCamera;
        private Sprite tile;
        private Material unlit;
        private Transform p1, p2;
        private SpriteRenderer p1Feedback;
        private SpriteRenderer p2Feedback;
        private SpriteRenderer[] p1DebugBoxes;
        private SpriteRenderer[] p2DebugBoxes;
        private long p1FeedbackStartTick = -1;
        private long p2FeedbackStartTick = -1;
        private long p1FeedbackUntilTick = -1;
        private long p2FeedbackUntilTick = -1;
        private static readonly Color[] DebugColors =
        {
            new Color(1f, .82f, .2f, .24f),
            new Color(.2f, .9f, .8f, .28f),
            new Color(1f, .2f, .2f, .34f),
            new Color(.78f, .35f, 1f, .28f),
            new Color(.55f, .25f, .95f, .16f)
        };
        private const float Edge = TrainingStage.HalfWidth / (float)Fix.Scale;

        public void Initialize(Camera camera, Material material)
        {
            stageCamera = camera;
            unlit = material;
            tile = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1),
                new Vector2(.5f, .5f), 1);
            var grid = new Color32(57, 67, 78, 255);
            var line = new Color32(150, 159, 159, 255);
            Box("Floor", transform, 0, -1.5f, Edge * 2, 3, grid, -4);
            for (int x = -(int)Edge; x <= Edge; x++)
            {
                Box("Grid", transform, x, 3, .015f, 6, grid, -3);
                Box("Distance mark", transform, x, -.12f, .035f, x % 5 == 0 ? .45f : .2f, line, -1);
            }
            for (int y = 1; y <= 6; y++)
                Box("Grid", transform, 0, y, Edge * 2, .015f, grid, -3);
            Box("Ground line", transform, 0, 0, Edge * 2, .035f, line, -1);
            Box("Left corner", transform, -Edge, 1.5f, .06f, 3, line, -1);
            Box("Right corner", transform, Edge, 1.5f, .06f, 3, line, -1);
            p1 = Fighter("P1", new Color32(55, 191, 185, 255));
            p2 = Fighter("P2", new Color32(233, 134, 84, 255));
            p1Feedback = CreateFeedback("P1 contact feedback");
            p2Feedback = CreateFeedback("P2 contact feedback");
            p1DebugBoxes = CreateDebugBoxes("P1 combat boxes");
            p2DebugBoxes = CreateDebugBoxes("P2 combat boxes");
        }

        private Transform Fighter(string label, Color color)
        {
            var root = new GameObject(label).transform;
            root.SetParent(transform, false);
            Box("Boots", root, 0, .1f, .68f, .2f, color * .75f, 1);
            Box("Body", root, 0, .68f, .55f, 1.05f, color, 1);
            Box("Head", root, .06f, 1.35f, .38f, .30f, color, 1);
            Box("Glove", root, .29f, 1.02f, .28f, .24f, Color.white, 2);
            return root;
        }

        private SpriteRenderer CreateFeedback(string label)
        {
            var renderer = new GameObject(label).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(transform, false);
            renderer.transform.localScale = new Vector3(.9f, 1.8f, 1);
            renderer.sharedMaterial = unlit;
            renderer.sprite = tile;
            renderer.sortingOrder = 5;
            renderer.enabled = false;
            return renderer;
        }

        private void Box(string label, Transform parent, float x, float y,
            float width, float height, Color color, int order)
        {
            var piece = new GameObject(label).AddComponent<SpriteRenderer>();
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = new Vector3(x, y);
            piece.transform.localScale = new Vector3(width, height, 1);
            if (unlit != null) piece.sharedMaterial = unlit;
            piece.sprite = tile;
            piece.color = color;
            piece.sortingOrder = order;
        }

        private SpriteRenderer[] CreateDebugBoxes(string label)
        {
            var renderers = new SpriteRenderer[5];
            for (int i = 0; i < renderers.Length; i++)
            {
                var box = new GameObject($"{label} {i}").AddComponent<SpriteRenderer>();
                box.transform.SetParent(transform, false);
                box.sharedMaterial = unlit;
                box.sprite = tile;
                box.color = DebugColors[i];
                box.sortingOrder = 4;
                box.enabled = false;
                renderers[i] = box;
            }
            return renderers;
        }

        public void Draw(SimulationState state, CharacterDefinition p1Character, CharacterDefinition p2Character)
        {
            Pose(p1, state.P1);
            Pose(p2, state.P2);
            UpdateContactFeedback(state);
            DrawDebugBoxes(state.P1, p1Character, p1DebugBoxes);
            DrawDebugBoxes(state.P2, p2Character, p2DebugBoxes);
            // Pillarbox exceptionally wide windows instead of cropping heads or showing beyond the walls.
            float screenAspect = Screen.width / (float)Mathf.Max(1, Screen.height);
            float aspect = Mathf.Clamp(screenAspect, .01f, Edge / 3.6f);
            float viewportWidth = Mathf.Min(1, aspect / Mathf.Max(.01f, screenAspect));
            stageCamera.rect = new Rect((1 - viewportWidth) * .5f, 0, viewportWidth, 1);
            stageCamera.aspect = aspect;
            float halfWidth = Mathf.Clamp(3.6f * aspect, 6, Edge);
            stageCamera.orthographicSize = halfWidth / aspect;
            float midpoint = (p1.position.x + p2.position.x) * .5f;
            float x = Mathf.Clamp(midpoint, -Edge + halfWidth, Edge - halfWidth);
            float follow = Mathf.Min(1, Mathf.Max(p1.position.y, p2.position.y) * .4f);
            stageCamera.transform.position = new Vector3(x, 1.35f + follow, -10);
        }

        private void UpdateContactFeedback(SimulationState state)
        {
            for (int i = 0; i < state.EventCount; i++)
            {
                SimEvent simEvent = state.GetEvent(i);
                Color color;
                switch (simEvent.Type)
                {
                    case SimEventType.HitLanded:
                    case SimEventType.ProjectileHit:
                        color = new Color(1f, .22f, .18f, .9f);
                        break;
                    case SimEventType.HitBlocked:
                        color = new Color(.2f, .7f, 1f, .9f);
                        break;
                    case SimEventType.ThrowSuccess:
                        color = new Color(1f, .62f, .12f, .95f);
                        break;
                    case SimEventType.ThrowTech:
                    case SimEventType.Clash:
                        color = new Color(.85f, .35f, 1f, .95f);
                        break;
                    default:
                        continue;
                }

                if (simEvent.Type == SimEventType.Clash)
                {
                    SetFeedback(p1Feedback, ref p1FeedbackStartTick, ref p1FeedbackUntilTick,
                        state.P1, state.Tick, color);
                    SetFeedback(p2Feedback, ref p2FeedbackStartTick, ref p2FeedbackUntilTick,
                        state.P2, state.Tick, color);
                }
                else if (simEvent.Target == PlayerId.P1)
                {
                    SetFeedback(p1Feedback, ref p1FeedbackStartTick, ref p1FeedbackUntilTick,
                        state.P1, state.Tick, color);
                }
                else
                {
                    SetFeedback(p2Feedback, ref p2FeedbackStartTick, ref p2FeedbackUntilTick,
                        state.P2, state.Tick, color);
                }
            }

            UpdateFeedbackPosition(p1Feedback, state.P1, state.Tick,
                p1FeedbackStartTick, p1FeedbackUntilTick);
            UpdateFeedbackPosition(p2Feedback, state.P2, state.Tick,
                p2FeedbackStartTick, p2FeedbackUntilTick);
        }

        private static void SetFeedback(SpriteRenderer renderer, ref long startTick,
            ref long untilTick, FighterState fighter, long tick, Color color)
        {
            startTick = tick;
            untilTick = tick + 4;
            renderer.color = color;
            UpdateFeedbackPosition(renderer, fighter, tick, startTick, untilTick);
        }

        private static void UpdateFeedbackPosition(SpriteRenderer renderer,
            FighterState fighter, long tick, long startTick, long untilTick)
        {
            renderer.enabled = tick >= startTick && tick <= untilTick;
            if (renderer.enabled)
            {
                renderer.transform.position = new Vector3(
                    fighter.PositionX.Raw / (float)Fix.Scale,
                    fighter.PositionY.Raw / (float)Fix.Scale + 1.1f, 0);
            }
        }

        private static void DrawDebugBoxes(FighterState fighter, CharacterDefinition character, SpriteRenderer[] renderers)
        {
            SetDebugBox(renderers[0], fighter, character.Pushbox);
            SetDebugBox(renderers[1], fighter, character.GetHurtbox(0));
            SetDebugBox(renderers[3], fighter, character.ThrowboxCount > 0 ? character.GetThrowbox(0) : (CombatBox?)null);
            SetDebugBox(renderers[4], fighter, character.ProximityGuardbox);

            CombatBox? activeBox = null;
            if (fighter.StateId == FighterStateId.Attack &&
                character.TryGetMove(fighter.ActiveMoveId, out MoveDefinition move))
            {
                int authoredFrame = fighter.StateFrame + 1;
                for (int i = 0; i < move.HitboxCount; i++)
                {
                    MoveHitbox hitbox = move.GetHitbox(i);
                    if (authoredFrame >= hitbox.FrameStart && authoredFrame <= hitbox.FrameEnd)
                    {
                        activeBox = hitbox.Box;
                        break;
                    }
                }
            }
            SetDebugBox(renderers[2], fighter, activeBox);
        }

        private static void SetDebugBox(SpriteRenderer renderer, FighterState fighter, CombatBox? box)
        {
            if (!box.HasValue)
            {
                renderer.enabled = false;
                return;
            }

            CombatBox value = box.Value;
            long localX = (int)fighter.Facing > 0 ? value.X : -(long)value.X - value.Width;
            float left = (fighter.PositionX.Raw + localX) / (float)Fix.Scale;
            float bottom = (fighter.PositionY.Raw + value.Y) / (float)Fix.Scale;
            renderer.transform.position = new Vector3(left + value.Width / (float)Fix.Scale * .5f,
                bottom + value.Height / (float)Fix.Scale * .5f, 0);
            renderer.transform.localScale = new Vector3(value.Width / (float)Fix.Scale,
                value.Height / (float)Fix.Scale, 1);
            renderer.enabled = true;
        }

        private static void Pose(Transform root, FighterState state)
        {
            root.position = new Vector3(state.PositionX.Raw / (float)Fix.Scale,
                state.PositionY.Raw / (float)Fix.Scale);
            float height = 1, width = 1;
            switch (state.StateId)
            {
                case FighterStateId.PreJump:
                case FighterStateId.Landing:
                case FighterStateId.Crouch: height = .64f; break;
                case FighterStateId.Dash:
                case FighterStateId.AirDash:
                case FighterStateId.Backdash: height = .78f; width = 1.25f; break;
                case FighterStateId.Air: height = 1.08f; break;
            }
            root.localScale = new Vector3(width * (int)state.Facing, height, 1);
        }

        private void OnDestroy()
        {
            if (tile != null) Destroy(tile);
        }
    }
}
