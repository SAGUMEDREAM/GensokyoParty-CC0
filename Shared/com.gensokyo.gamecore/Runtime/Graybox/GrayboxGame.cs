// SPDX-License-Identifier: CC0-1.0
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using GP.Contracts;
using GP.Domain;
using GP.Session;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace GP.Graybox
{
    [DisallowMultipleComponent]
    public sealed class GrayboxGame : MonoBehaviour
    {
        [SerializeField] private TextAsset boardContent;
        [SerializeField] private TextAsset sessionVectors;

        private readonly Queue<SessionEvent> pending = new Queue<SessionEvent>();
        private readonly Color panelColor = new Color(0.08f, 0.13f, 0.14f);
        private readonly Color textColor = new Color(0.91f, 0.92f, 0.87f);
        private readonly Color accentColor = new Color(0.38f, 0.81f, 0.77f);
        private Dictionary<string, Transform> nodes;
        private Dictionary<string, BoardEdge> edges;
        private Dictionary<string, SpriteRenderer> tokens;
        private string[] seats;
        private BoardGraph board;
        private Camera boardCamera;
        private LocalSession session;
        private Func<long> clock;
        private IReadOnlyList<LegalAction> legalActions;
        private Text seatLabel;
        private Text timerLabel;
        private Text resultLabel;
        private Text landingLabel;
        private Text hintLabel;
        private Text titleLabel;
        private Font uiFont;
        private CanvasScaler scaler;
        private RectTransform card;
        private RectTransform actionBox;
        private readonly List<Button> buttons = new List<Button>();
        private Transform moving;
        private Vector3 moveStart;
        private Vector3 moveBend;
        private Vector3 moveEnd;
        private float moveTime;
        private float moveDuration;
        private float moveSplit;
        private Vector2Int viewport;
        private long commandNumber;
        private float incidentTime;
        private Transform incidentMark;
        private Material incidentMaterial;

        public PublicView View { get; private set; }
        public bool IsAnimating => moving != null || pending.Count != 0;
        public string LastLandingText => landingLabel.text;

        public void SetContent(TextAsset source, TextAsset vectors = null)
        {
            boardContent = source;
            sessionVectors = vectors;
        }

        private void Awake()
        {
            board = BoardJson.Read(boardContent);
#if GP_M0_BUILD_PROOF
            M0PlayerFixture.Verify(board, sessionVectors);
#endif
            nodes = transform.Find("Nodes").Cast<Transform>().ToDictionary(node => node.name, StringComparer.Ordinal);
            edges = board.Edges.ToDictionary(edge => edge.Id, StringComparer.Ordinal);
            tokens = transform.Find("2D Seats").GetComponentsInChildren<SpriteRenderer>()
                .ToDictionary(token => token.name, StringComparer.Ordinal);
            seats = tokens.Keys.OrderBy(seat => seat, StringComparer.Ordinal).ToArray();
            if (!board.NodeIds.SequenceEqual(nodes.Keys.OrderBy(id => id, StringComparer.Ordinal)) || seats.Length != 6)
                throw new InvalidOperationException("The scene needs an anchor per board node and six seat tokens.");

            boardCamera = transform.Find("Board Camera").GetComponent<Camera>();
            boardCamera.depth = 10;
            BuildUi();
            ResizeViewport();
            CreateIncidentMark();
            byte[] seed = new byte[32];
            using (RandomNumberGenerator random = RandomNumberGenerator.Create())
                random.GetBytes(seed);
            ResetMatch(() => (long)(Time.realtimeSinceStartupAsDouble * 1000), seed);
        }

        public void ResetMatch(Func<long> authorityClock, byte[] seed)
        {
            clock = authorityClock ?? throw new ArgumentNullException(nameof(authorityClock));
            long now = clock();
            session = new LocalSession(board, "graybox", "board-v1", seats, Enumerable.Repeat("00", seats.Length),
                true, seed, now);
            pending.Clear();
            moving = null;
            commandNumber = 0;
            incidentTime = 0;
            incidentMark.gameObject.SetActive(false);
            resultLabel.text = "";
            landingLabel.text = "";
            foreach (string id in seats)
            {
                Transform token = tokens[id].transform;
                token.SetPositionAndRotation(TokenPosition(id, "00"), boardCamera.transform.rotation);
                token.localScale = Vector3.one * 0.56f;
            }
            Refresh(now);
        }

        private void Update()
        {
            if (session == null)
                return;
            ResizeViewport();
            long now = clock();
            if (now >= View.DeadlineMs - LocalSession.SettlementMs)
                Accept(session.Timeout(View.TurnId, View.Revision, now), now);

            bool wasAnimating = IsAnimating;
            AdvancePresentation(Time.unscaledDeltaTime);
            if (wasAnimating && !IsAnimating)
                Refresh(now);

            long remaining = Math.Max(0, View.DeadlineMs - now);
            timerLabel.text = $"{(remaining + 999) / 1000}s";
            if (IsAnimating)
                return;
            if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame && View.Phase == TurnPhase.PreRoll)
                Submit(ActionType.Roll);
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && View.Phase == TurnPhase.RouteChoice &&
                (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
                TryPickRoute(Mouse.current.position.ReadValue());
            var touch = Touchscreen.current?.primaryTouch;
            if (touch != null && touch.press.wasPressedThisFrame && View.Phase == TurnPhase.RouteChoice)
                TryPickRoute(touch.position.ReadValue());
        }

        private void TryPickRoute(Vector2 screenPosition)
        {
            if (!boardCamera.pixelRect.Contains(screenPosition) ||
                !Physics.Raycast(boardCamera.ScreenPointToRay(screenPosition), out RaycastHit hit))
                return;
            LegalAction chosen = legalActions.FirstOrDefault(action => action.EdgeId != null &&
                edges[action.EdgeId].ToNodeId == hit.collider.name);
            if (chosen != null)
                Submit(chosen.Type, chosen.EdgeId);
        }

        private void Submit(ActionType type, string edgeId = null)
        {
            if (IsAnimating)
                return;
            long now = clock();
            var action = new ActionEnvelope(ActionEnvelope.CurrentVersion, $"local-{++commandNumber}", View.TurnId,
                View.Revision, type, edgeId);
            Accept(session.Submit(View.ActiveSeatId, action, now), now);
        }

        private void Accept(Reply reply, long now)
        {
            if (reply.Accepted)
            {
                foreach (SessionEvent item in reply.Events)
                    pending.Enqueue(item);
                Refresh(now);
            }
        }

        private void Refresh(long now)
        {
            SessionView current = session.GetView(View == null ? seats[0] : View.ActiveSeatId, now);
            View = current.Public;
            legalActions = current.Own != null && current.Own.SeatId == View.ActiveSeatId
                ? current.Own.LegalActions
                : session.GetView(View.ActiveSeatId, now).Own.LegalActions;
            seatLabel.text = $"Seat {Array.IndexOf(seats, View.ActiveSeatId) + 1}";
            hintLabel.text = IsAnimating ? "Moving…" : View.Phase == TurnPhase.PreRoll ? "Space to roll" : "Choose a route or click a tile";
            for (int index = 0; index < buttons.Count; index++)
            {
                Button button = buttons[index];
                button.gameObject.SetActive(index < legalActions.Count);
                button.onClick.RemoveAllListeners();
                if (index >= legalActions.Count)
                    continue;
                LegalAction action = legalActions[index];
                button.name = action.EdgeId ?? "Roll";
                button.interactable = !IsAnimating;
                button.GetComponentInChildren<Text>().text = action.Type == ActionType.Roll
                    ? "Roll dice"
                    : FormatRoute(edges[action.EdgeId]);
                button.onClick.AddListener(() => Submit(action.Type, action.EdgeId));
            }
        }

        private static string FormatRoute(BoardEdge edge) =>
            (edge.Kind == EdgeKind.Main ? "Main route" : "Shortcut") + $"  → {edge.ToNodeId}";

        private void AdvancePresentation(float elapsed)
        {
            if (incidentTime > 0)
            {
                incidentTime -= elapsed;
                float pulse = 0.55f + 0.15f * Mathf.Sin(incidentTime * 11);
                incidentMark.localScale = new Vector3(pulse, 0.06f, pulse);
                incidentMark.gameObject.SetActive(incidentTime > 0);
            }
            if (moving != null)
            {
                moveTime += elapsed;
                float fraction = Mathf.Clamp01(moveTime / moveDuration);
                Vector3 position = moveSplit <= 0 ? Vector3.Lerp(moveStart, moveEnd, fraction)
                    : fraction < moveSplit ? Vector3.Lerp(moveStart, moveBend, fraction / moveSplit)
                    : Vector3.Lerp(moveBend, moveEnd, (fraction - moveSplit) / (1 - moveSplit));
                moving.position = position + Vector3.up * (Mathf.Sin(fraction * Mathf.PI) * 0.16f);
                if (fraction < 1)
                    return;
                moving.position = moveEnd;
                moving = null;
            }
            while (pending.Count > 0)
            {
                SessionEvent item = pending.Dequeue();
                switch (item.Kind)
                {
                    case EventKind.Rolled:
                        resultLabel.text = $"{SeatName(item.SeatId)} rolled {item.Dice}";
                        break;
                    case EventKind.Moved:
                        moving = tokens[item.SeatId].transform;
                        moveStart = moving.position;
                        moveEnd = TokenPosition(item.SeatId, item.NodeId);
                        moveSplit = 0;
                        moveDuration = 0.20f;
                        BoardEdge edge = edges[item.EdgeId];
                        if (edge.Kind == EdgeKind.Shortcut)
                        {
                            Vector3 from = nodes[edge.FromNodeId].position;
                            from.y = 0;
                            Transform firstSegment = transform.Find($"Routes/{edge.Id}/From");
                            moveBend = firstSegment.position * 2 - from + (moveStart - from);
                            float first = Vector3.Distance(moveStart, moveBend);
                            float second = Vector3.Distance(moveBend, moveEnd);
                            moveSplit = first / (first + second);
                            moveDuration = 0.40f;
                        }
                        moveTime = 0;
                        return;
                    case EventKind.Landed:
                        if (landingLabel.text.Length == 0)
                        {
                            incidentTime = 2.4f;
                            incidentMark.gameObject.SetActive(true);
                        }
                        landingLabel.text = $"{SeatName(item.SeatId)} landed on {item.NodeId}";
                        break;
                }
            }
        }

        private string SeatName(string id) => $"Seat {Array.IndexOf(seats, id) + 1}";

        private Vector3 TokenPosition(string seat, string node)
        {
            int slot = Array.IndexOf(seats, seat);
            return nodes[node].position + Vector3.up * 0.58f
                + boardCamera.transform.right * ((slot % 3 - 1) * 0.48f)
                + boardCamera.transform.up * ((0.5f - slot / 3) * 0.49f);
        }

        private void CreateIncidentMark()
        {
            Transform tile = nodes["18"];
            var mark = new GameObject("Incident signal", typeof(MeshFilter), typeof(MeshRenderer));
            incidentMark = mark.transform;
            incidentMark.SetParent(transform, false);
            incidentMark.position = tile.position + Vector3.up * 0.8f;
            mark.GetComponent<MeshFilter>().sharedMesh = tile.GetComponent<MeshFilter>().sharedMesh;
            incidentMaterial = new Material(tile.GetComponent<MeshRenderer>().sharedMaterial) { color = accentColor };
            mark.GetComponent<MeshRenderer>().sharedMaterial = incidentMaterial;
            mark.SetActive(false);
        }

        private void OnDestroy()
        {
            if (incidentMaterial != null)
                Destroy(incidentMaterial);
        }

        private void BuildUi()
        {
            uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvasObject = new GameObject("Turn controls", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 1;
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var events = new GameObject("Local pointer", typeof(EventSystem), typeof(InputSystemUIInputModule));
                events.transform.SetParent(transform, false);
                events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }

            card = CreateRect(canvasObject.transform, "Turn panel", Vector2.zero, new Vector2(0.23f, 1));
            card.gameObject.AddComponent<Image>().color = panelColor;
            titleLabel = AddLabel(card, "Gensokyo Party", 25, 48);
            titleLabel.fontStyle = FontStyle.Bold;
            seatLabel = AddLabel(card, "", 34, 122);
            seatLabel.fontStyle = FontStyle.Bold;
            timerLabel = AddLabel(card, "", 22, 174);
            timerLabel.color = accentColor;
            resultLabel = AddLabel(card, "", 20, 228);
            landingLabel = AddLabel(card, "", 18, 270);
            hintLabel = AddLabel(card, "", 18, 320);
            actionBox = CreateRect(card, "Legal actions", Vector2.zero, Vector2.one);
            for (int index = 0; index < 2; index++)
                buttons.Add(CreateButton(actionBox, 382 + 63 * index));
        }

        private void ResizeViewport()
        {
            var size = new Vector2Int(Screen.width, Screen.height);
            if (size == viewport || size.x <= 0 || size.y <= 0)
                return;
            viewport = size;
            bool portrait = size.x * 1.05f < size.y;
            boardCamera.rect = portrait ? new Rect(0, 0.35f, 1, 0.65f) : new Rect(0.23f, 0, 0.77f, 1);
            float viewAspect = (float)size.x * boardCamera.rect.width / (size.y * boardCamera.rect.height);
            boardCamera.orthographicSize = Mathf.Max(8.4f, 8f / viewAspect);
            scaler.referenceResolution = portrait ? new Vector2(720, 1280) : new Vector2(1280, 720);
            scaler.matchWidthOrHeight = portrait ? 0 : 1;
            card.anchorMax = portrait ? new Vector2(1, 0.35f) : new Vector2(0.23f, 1);
            actionBox.anchorMin = portrait ? new Vector2(0.51f, 0) : Vector2.zero;
            int[] tops = portrait ? new[] { 22, 66, 119, 160, 204, 253 } : new[] { 48, 122, 174, 228, 270, 320 };
            Text[] labels = { titleLabel, seatLabel, timerLabel, resultLabel, landingLabel, hintLabel };
            for (int index = 0; index < labels.Length; index++)
            {
                RectTransform slot = labels[index].rectTransform;
                slot.anchorMax = new Vector2(portrait ? 0.54f : 1, 1);
                slot.offsetMin = new Vector2(26, -tops[index] - 52);
                slot.offsetMax = new Vector2(-18, -tops[index]);
            }
            for (int index = 0; index < buttons.Count; index++)
            {
                int top = (portrait ? 76 : 382) + 63 * index;
                var slot = (RectTransform)buttons[index].transform;
                slot.offsetMin = new Vector2(24, -top - 48);
                slot.offsetMax = new Vector2(-24, -top);
            }
        }

        private Text AddLabel(Transform parent, string content, int size, int top)
        {
            RectTransform slot = CreateRect(parent, "Label", new Vector2(0, 1), Vector2.one);
            slot.offsetMin = new Vector2(26, -top - 52);
            slot.offsetMax = new Vector2(-18, -top);
            var text = slot.gameObject.AddComponent<Text>();
            text.font = uiFont;
            text.fontSize = size;
            text.color = textColor;
            text.text = content;
            text.alignment = TextAnchor.UpperLeft;
            text.raycastTarget = false;
            return text;
        }

        private Button CreateButton(Transform parent, int top)
        {
            RectTransform slot = CreateRect(parent, "Action", new Vector2(0, 1), Vector2.one);
            slot.offsetMin = new Vector2(24, -top - 48);
            slot.offsetMax = new Vector2(-24, -top);
            var image = slot.gameObject.AddComponent<Image>();
            var button = slot.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = accentColor;
            colors.highlightedColor = new Color(0.64f, 0.95f, 0.86f);
            colors.pressedColor = new Color(0.30f, 0.65f, 0.63f);
            button.colors = colors;
            Text label = AddLabel(slot, "", 19, 0);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.offsetMin = Vector2.zero;
            label.rectTransform.offsetMax = Vector2.zero;
            label.color = panelColor;
            label.alignment = TextAnchor.MiddleCenter;
            return button;
        }

        private static RectTransform CreateRect(Transform parent, string name, Vector2 minimum, Vector2 maximum)
        {
            var item = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            item.SetParent(parent, false);
            item.anchorMin = minimum;
            item.anchorMax = maximum;
            item.offsetMin = Vector2.zero;
            item.offsetMax = Vector2.zero;
            return item;
        }
    }
}
