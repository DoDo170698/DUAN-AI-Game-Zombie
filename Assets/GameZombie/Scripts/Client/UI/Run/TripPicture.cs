using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>
    /// The end of a run on one sheet of 1920 x 1080: how far, how long, who with what (roguelite-run/04-ui-spec.md section 7.5).
    /// Nothing in it depends on the window.
    /// </summary>
    internal sealed class TripPicture : VisualElement
    {
        public const int Width = 1920, Height = 1080;
        private const float HandWidth = 264f;
        /// <summary>The team did not get to the end of its last road.</summary>
        private const float LostRoad = 0.5f;

        /// <param name="backdrop">A picture of the town, or null.</param>
        public TripPicture(TripSummary trip, Texture2D backdrop)
        {
            foreach (string name in new[] { "gz-root", "gz-trip" }) AddToClassList(name);
            pickingMode = PickingMode.Ignore;
            if (backdrop != null)
            {
                Add(new Backdrop(backdrop, column: false, still: true));
                UiKit.Block(this, "gz-trip__shade").StretchToParentSize();
            }
            RunConfig run = trip.Config.Run;
            UiKit.Plate(UiKit.At(UiKit.Block(this), left: 64f, top: 40f), "t-title", trip.Won ? UiText.Won : UiText.FellAt(UiText.Place(trip.Stage, run)));
            VisualElement corner = UiKit.At(UiKit.Block(this), top: 40f, right: 64f);
            corner.style.alignItems = Align.FlexEnd;
            UiKit.Text(corner, "t-number", Application.productName);
            UiKit.Text(corner, "t-body is-second", UiText.FullDay(trip.Day));

            VisualElement frame = UiKit.At(UiKit.Block(this), left: 64f, top: 150f, width: 1140f, height: 570f);
            if (RunMapLayout.Fits(trip.Stage, run))
            {
                var map = new RunMap();
                frame.Add(map);
                map.Show(trip.Stage, run, trip.Won);
                map.Grow(LostRoad);
            }
            else List(frame, trip);
            Figures(UiKit.At(UiKit.Block(this), left: 1240f, top: 150f, width: 616f, height: 570f), trip);

            float cardSize = CardCell.SizeFor(System.Array.ConvertAll(trip.People, p => p.Cards), trip.Config.Cards, HandWidth);
            for (int i = 0; i < trip.People.Length; i++) One(trip.People[i], trip, 64f + i * (288f + 12f), cardSize);
        }

        /// <summary>A run the map was not drawn for: the stages by name.</summary>
        private static void List(VisualElement frame, TripSummary trip)
        {
            VisualElement words = Board(frame, 0.4f);
            for (int i = 0; i <= trip.Stage.Stage; i++) UiKit.Text(words, "t-title gz-route__ink", UiText.StageLine(trip.Stage, i, trip.Config.Run));
        }

        private static VisualElement Board(VisualElement parent, float tilt)
        {
            UiKit.Block(parent, "gz-route__paper").style.rotate = new Rotate(tilt);
            return UiKit.Block(parent, "gz-board__words");
        }

        private static void Figures(VisualElement frame, TripSummary trip)
        {
            VisualElement words = Board(frame, 0.8f);
            UiKit.Text(words, "t-body gz-route__ink", trip.Won ? UiText.ArrivedAt : UiText.StoppedAt);
            UiKit.Text(words, "t-display gz-trip__clock gz-route__ink", trip.Clock);
            UiKit.Text(words, "t-button gz-route__ink", UiText.Nights[trip.Stage.Variant.Difficulty] + (trip.Seconds < 0 ? "" : " · " + UiText.MatchTime(trip.Seconds)));
            if (trip.IsDaily) UiKit.Text(words, "t-number gz-route__ink", UiText.Daily + ": " + (trip.IsPractice ? UiText.Practice : UiText.Points(trip.Score)));
            UiKit.Text(words, "t-body is-wrapped gz-route__ink", UiText.TeamCardList(UiText.CardList(trip.TeamCards, trip.Config.Cards))).style.marginTop = 10f;
            foreach (Moment moment in trip.Moments)
            {
                VisualElement line = UiKit.Block(words, "gz-row gz-trip__moment");
                UiKit.Text(line, "t-body is-bold gz-route__ink gz-moment__time", UiText.Clock(moment.At));
                UiKit.Text(line, "t-body is-wrapped gz-route__ink gz-moment__words", UiText.MomentLine(moment, NameOf(trip, moment.Who, UiText.WholeTeam), NameOf(trip, moment.Whom, "")));
            }
            UiKit.At(UiKit.Text(words, "t-body is-bold gz-route__ink", UiText.TripCode(trip.Stage.Seed)), left: 0f, bottom: 0f);
        }

        private static string NameOf(TripSummary trip, int id, string otherwise) => id >= 0 && id < trip.People.Length ? trip.People[id].Name : otherwise;

        private void One(TripSummary.Person person, TripSummary trip, float left, float cardSize)
        {
            bool made = person.Outcome == SurvivorOutcome.Escaped;
            VisualElement box = UiKit.At(UiKit.Block(this, "gz-panel gz-trip__person"), left: left, top: 752f);
            VisualElement head = UiKit.Block(box, "gz-row");
            VisualElement face = UiKit.Block(head, "gz-trip__face gz-face-" + person.Id);
            VisualElement beside = UiKit.Block(head);
            beside.style.marginLeft = 12f;
            if (person.IsBot) UiKit.Text(beside, "t-small gz-tag", UiText.Bot).style.alignSelf = Align.FlexStart;
            if (!made)
            {
                var grey = new FilterFunction(FilterFunctionType.Grayscale);
                grey.AddParameter(new FilterParameter(1f));
                face.style.filter = new StyleList<FilterFunction>(new System.Collections.Generic.List<FilterFunction> { grey });
                face.style.opacity = 0.6f;
                UiKit.Text(beside, "t-body is-danger-text", UiText.Outcome(person.Outcome)).style.marginTop = 8f;
            }
            UiKit.Text(box, "t-button gz-name gz-trip__name", person.Name);
            VisualElement title = UiKit.Block(box, "gz-row");
            var star = new GzIcon(Icon.None, 18f);
            star.Set(Icon.Star, Palette.Warn);
            star.style.marginRight = 6f;
            title.Add(star);
            UiKit.Text(title, "t-small is-warn", UiText.Title(person.Title));
            CardCell.Lay(UiKit.Block(box, "gz-row gz-trip__hand"), person.Cards, trip.Config.Cards, cardSize);
        }
    }

    /// <summary>
    /// Draws a <see cref="TripPicture"/> into a texture with a panel of its own, so a small or narrow window makes the same
    /// picture. Whoever makes one has to dispose of it.
    /// </summary>
    internal sealed class TripPainter : System.IDisposable
    {
        internal const string HostName = "Trip picture";

        private readonly GameObject _host;
        private readonly PanelSettings _settings;

        /// <param name="like">The panel of the game: its fonts, colours and shaders.</param>
        public TripPainter(TripSummary trip, Texture2D backdrop, PanelSettings like)
        {
            Texture = new RenderTexture(TripPicture.Width, TripPicture.Height, 24) { name = "Trip picture" };
            _settings = Object.Instantiate(like);
            _settings.targetTexture = Texture;
            _settings.clearColor = true;
            // It is written into the texture as it is, in linear light.
            _settings.colorClearValue = Palette.Ink.linear;
            // It is no part of the screen, so no pointer is ever over it.
            _settings.SetScreenToPanelSpaceFunction(_ => new Vector2(float.NaN, float.NaN));
            // Never a child of the shell: a document below another one hands its content to the panel of that one, and the
            // picture stays empty.
            _host = new GameObject(HostName);
            Object.DontDestroyOnLoad(_host);
            _host.SetActive(false);
            var document = _host.AddComponent<UIDocument>();
            document.panelSettings = _settings;
            _host.SetActive(true);
            document.rootVisualElement.pickingMode = PickingMode.Ignore;
            document.rootVisualElement.Add(new TripPicture(trip, backdrop));
        }

        public RenderTexture Texture { get; }

        /// <summary>As the file for it. The panel needs a frame or two before there is anything to see.</summary>
        public byte[] ToPng()
        {
            var copy = new Texture2D(Texture.width, Texture.height, TextureFormat.RGB24, false);
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = Texture;
            copy.ReadPixels(new Rect(0f, 0f, Texture.width, Texture.height), 0, 0);
            RenderTexture.active = before;
            byte[] png = copy.EncodeToPNG();
            Object.Destroy(copy);
            return png;
        }

        public void Dispose()
        {
            // At once: without its texture the panel would be drawn on the screen for the rest of this frame.
            _host.SetActive(false);
            _settings.targetTexture = null;
            Object.Destroy(_host);
            Object.Destroy(_settings);
            Texture.Release();
            Object.Destroy(Texture);
        }
    }
}
