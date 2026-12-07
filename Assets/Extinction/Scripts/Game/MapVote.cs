using System;
using System.Collections.Generic;
using System.Linq;
using Extinction.Lobby;
using TMPro;
using UnityEngine;

namespace Extinction.Game
{
    /// <summary>
    /// The map vote you get after dropping into a mode hole: a row of boards floats in front of you, one per
    /// map that supports the mode, with a timer. Poke (VR) or click (PC) a board to vote; you can change your
    /// vote until the timer runs out. Most votes wins, ties are random. Playing solo, your vote decides (AI
    /// don't vote; no vote = random). Votes are kept per voter id so network players can be added later:
    /// call <see cref="ReceiveVote"/> with their id, and listen to <see cref="VoteCast"/> to send yours.
    /// </summary>
    public class MapVote : MonoBehaviour
    {
        public const string LocalVoter = "local";
        public static MapVote Current { get; private set; }
        /// <summary>Fired when anyone's vote changes (voter id, map). For the network layer later.</summary>
        public static event Action<string, GameMap> VoteCast;

        public float seconds = 12f;
        public GameMode mode;
        /// <summary>Online: the room's host ends the vote and the network layer loads the map.</summary>
        public bool networked;
        public GameMap[] maps = new GameMap[0];

        readonly Dictionary<string, GameMap> _votes = new Dictionary<string, GameMap>();
        readonly List<VoteBoard> _boards = new List<VoteBoard>();
        TextMeshPro _header;
        Transform _panel;
        float _endsAt;
        bool _done;
        int _lastShownSecond = -1;

        /// <summary>Starts a vote in the current scene (the lobby).</summary>
        public static MapVote Begin(GameMode mode, GameMap[] maps)
        {
            if (Current != null) return Current;
            var go = new GameObject("Map Vote");
            var vote = go.AddComponent<MapVote>();
            vote.mode = mode;
            vote.maps = maps;
            return vote;
        }

        /// <summary>Online vote: same boards, but the room's host decides when it ends (<see cref="ShowWinner"/>).</summary>
        public static MapVote BeginNetworked(GameMode mode, GameMap[] maps, float secondsLeft)
        {
            if (Current != null) Destroy(Current.gameObject);
            var go = new GameObject("Map Vote (online)");
            var vote = go.AddComponent<MapVote>();
            vote.mode = mode;
            vote.maps = maps;
            vote.networked = true;
            vote.seconds = Mathf.Max(0f, secondsLeft);
            return vote;
        }

        /// <summary>Removes a voter (they left the room).</summary>
        public void RemoveVoter(string voter)
        {
            if (_votes.Remove(voter)) RefreshBoards();
        }

        /// <summary>Most votes wins; ties (and no votes) are random.</summary>
        public GameMap PickWinner()
        {
            if (_votes.Count == 0) return maps[UnityEngine.Random.Range(0, maps.Length)];
            int best = maps.Max(VotesFor);
            var tied = maps.Where(m => VotesFor(m) == best).ToArray();
            return tied[UnityEngine.Random.Range(0, tied.Length)];
        }

        /// <summary>Online: show the winning board (the network layer loads the map).</summary>
        public void ShowWinner(GameMap winner)
        {
            if (_done) return;
            _done = true;
            if (_header != null) _header.text = $"{GameSession.MapTitle(winner)}!\n<size=55%>{GameSession.Title(mode)}</size>";
            foreach (var b in _boards) b.SetWinner(b.map == winner);
            Sfx.Play(Sfx.Go);
        }

        /// <summary>Editor screenshots: builds the boards in place (no timer, no loading) and returns the vote object.</summary>
        public static MapVote Preview(GameMode mode, GameMap[] maps, Vector3 headPos, Vector3 forward, GameMap? localVote)
        {
            var go = new GameObject("Map Vote (preview)");
            var vote = go.AddComponent<MapVote>();
            vote.mode = mode;
            vote.maps = maps;
            vote.BuildPanel();
            forward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
            go.transform.SetPositionAndRotation(headPos + forward * 1.25f + Vector3.down * 0.12f, Quaternion.LookRotation(forward));
            if (localVote.HasValue) vote._votes[LocalVoter] = localVote.Value;
            vote.RefreshBoards();
            if (vote._header != null) vote._header.text = $"{GameSession.Title(mode)}\n<size=55%>pick a map  ·  9</size>";
            return vote;
        }

        void Awake() => Current = this;
        void OnDestroy() { if (Current == this) Current = null; }

        void Start()
        {
            if (_panel != null) return; // a preview
            _endsAt = Time.time + seconds;
            BuildPanel();
            PlaceInFrontOfPlayer(true);
            Sfx.Play(Sfx.Pickup);
        }

        public void CastLocalVote(GameMap map) => ReceiveVote(LocalVoter, map);

        public void ReceiveVote(string voter, GameMap map)
        {
            if (_done || !maps.Contains(map)) return;
            _votes[voter] = map;
            VoteCast?.Invoke(voter, map);
            Sfx.Play(Sfx.Beep, null, 0.6f, 1.3f);
            RefreshBoards();
        }

        public int VotesFor(GameMap map) => _votes.Values.Count(v => v == map);
        public bool LocalVotedFor(GameMap map) => _votes.TryGetValue(LocalVoter, out var m) && m == map;

        void Update()
        {
            if (_done) return;
            PlaceInFrontOfPlayer(false);
            int left = Mathf.CeilToInt(Mathf.Max(0f, _endsAt - Time.time));
            if (left != _lastShownSecond)
            {
                _lastShownSecond = left;
                if (_header != null)
                    _header.text = $"{GameSession.Title(mode)}\n<size=55%>pick a map  ·  {left}</size>";
            }
            if (Time.time >= _endsAt && !networked) Finish();
        }

        void Finish()
        {
            _done = true;
            GameMap winner = PickWinner();
            if (_header != null) _header.text = $"{GameSession.MapTitle(winner)}!\n<size=55%>{GameSession.Title(mode)}</size>";
            foreach (var b in _boards) b.SetWinner(b.map == winner);
            Sfx.Play(Sfx.Go);
            StartCoroutine(LoadAfter(winner, 1.2f));
        }

        System.Collections.IEnumerator LoadAfter(GameMap map, float delay)
        {
            yield return new WaitForSeconds(delay);
            GameSession.StartMatch(mode, map);
        }

        void RefreshBoards()
        {
            foreach (var b in _boards) b.Refresh(VotesFor(b.map), LocalVotedFor(b.map));
        }

        // ------------------------------------------------------------------ the floating panel

        void BuildPanel()
        {
            _panel = new GameObject("Vote Panel").transform;
            _panel.SetParent(transform, false);

            _header = MakeText(_panel, "Header", "", new Vector3(0f, 0.36f, 0f), 0.9f, new Color(1f, 0.95f, 0.8f));
            _header.outlineWidth = 0.2f;
            _header.outlineColor = new Color32(40, 25, 15, 255);

            float spacing = 0.58f;
            for (int i = 0; i < maps.Length; i++)
            {
                float x = (i - (maps.Length - 1) * 0.5f) * spacing;
                float yaw = x * 22f; // gently curved row, each board turned towards you
                var board = VoteBoard.Create(this, maps[i], _panel, new Vector3(x, 0f, Mathf.Abs(x) * -0.18f), Quaternion.Euler(0f, yaw, 0f));
                _boards.Add(board);
            }
            RefreshBoards();
        }

        void PlaceInFrontOfPlayer(bool snap)
        {
            var cam = Camera.main;
            if (cam == null || _panel == null) return;
            var head = cam.transform;
            Vector3 flat = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (flat.sqrMagnitude < 1e-3f) flat = head.up;
            flat.Normalize();
            Vector3 target = head.position + flat * 1.25f + Vector3.down * 0.12f;
            Quaternion rot = Quaternion.LookRotation(flat, Vector3.up);
            if (snap)
            {
                transform.SetPositionAndRotation(target, rot);
                return;
            }
            // Follow lazily: only when you've moved or turned well away, so it's easy to poke.
            Vector3 toPanel = Vector3.ProjectOnPlane(transform.position - head.position, Vector3.up);
            bool away = (transform.position - target).magnitude > 1.2f || Vector3.Angle(toPanel, flat) > 55f;
            if (away || _following)
            {
                _following = (transform.position - target).magnitude > 0.05f;
                float k = 1f - Mathf.Exp(-4f * Time.deltaTime);
                transform.SetPositionAndRotation(Vector3.Lerp(transform.position, target, k), Quaternion.Slerp(transform.rotation, rot, k));
            }
        }

        bool _following;

        internal static TextMeshPro MakeText(Transform parent, string name, string text, Vector3 localPos, float fontSize, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.rectTransform.sizeDelta = new Vector2(2.4f, 0.5f);
            return tmp;
        }
    }

    /// <summary>One map's board in the vote: poke or click it to vote for that map.</summary>
    public class VoteBoard : MonoBehaviour, IPokeable
    {
        public GameMap map;
        MapVote _vote;
        TextMeshPro _label;
        Renderer _plate;
        float _lastPoke = -10f;

        internal static VoteBoard Create(MapVote vote, GameMap map, Transform parent, Vector3 localPos, Quaternion localRot)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "VoteBoard_" + map;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = new Vector3(0.52f, 0.34f, 0.03f);
            var col = go.GetComponent<BoxCollider>();
            col.isTrigger = true; // pokeable, but never something your flippers push off
            var board = go.AddComponent<VoteBoard>();
            board.map = map;
            board._vote = vote;
            board._plate = go.GetComponent<Renderer>();
            var art = GameArt.Instance;
            if (art != null && art.voteBoard != null) board._plate.sharedMaterial = art.voteBoard;

            // Text sits just in front of the board, not scaled with the cube.
            var holder = new GameObject("Text").transform;
            holder.SetParent(parent, false);
            holder.localPosition = localPos + localRot * new Vector3(0f, 0f, -0.02f);
            holder.localRotation = localRot;
            board._label = MapVote.MakeText(holder, "Label", "", Vector3.zero, 0.42f, new Color(0.3f, 0.16f, 0.08f));
            board._label.rectTransform.sizeDelta = new Vector2(0.5f, 0.32f);
            return board;
        }

        void OnTriggerEnter(Collider other)
        {
            var tip = other.GetComponent<Fingertip>();
            if (tip != null) Poke(tip);
        }

        public void Poke(Fingertip tip)
        {
            if (Time.time - _lastPoke < 0.3f || _vote == null) return;
            _lastPoke = Time.time;
            if (tip != null) tip.Haptic();
            _vote.CastLocalVote(map);
        }

        internal void Refresh(int votes, bool mine)
        {
            if (_label == null) return;
            string tick = mine ? "<color=#2e7d32>YOUR VOTE</color>" : "<color=#8a6a4a>poke to vote</color>";
            _label.text = $"{GameSession.MapTitle(map)}\n<size=55%>{GameSession.MapBlurb(map)}</size>\n<size=60%>votes: {votes}   {tick}</size>";
            transform.localScale = mine ? new Vector3(0.56f, 0.37f, 0.03f) : new Vector3(0.52f, 0.34f, 0.03f);
        }

        internal void SetWinner(bool won)
        {
            if (_plate != null && !won) _plate.enabled = false;
            if (_label != null && !won) _label.enabled = false;
        }
    }
}
