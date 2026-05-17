using System.Linq;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;

namespace AnimeCollection.ViewModels;

public partial class StatsViewModel : ViewModelBase
{
    private static readonly SKColor[] Palette =
    [
        SKColor.Parse("#e94560"),
        SKColor.Parse("#0f3460"),
        SKColor.Parse("#533483"),
        SKColor.Parse("#1a6b3c"),
        SKColor.Parse("#e67e22"),
        SKColor.Parse("#2980b9"),
        SKColor.Parse("#8e44ad"),
        SKColor.Parse("#16a085"),
    ];

    private static readonly SKColor[] RatingColors =
    [
        SKColor.Parse("#c0392b"),
        SKColor.Parse("#e67e22"),
        SKColor.Parse("#f1c40f"),
        SKColor.Parse("#2ecc71"),
        SKColor.Parse("#27ae60"),
    ];

    private readonly CollectionViewModel _collection;

    public ISeries[] GroupSeries  { get; private set; } = [];
    public ISeries[] RatingSeries { get; private set; } = [];
    public Axis[]    RatingXAxes  { get; private set; } = [];
    public Axis[]    RatingYAxes  { get; private set; } = [];

    public StatsViewModel(CollectionViewModel collection)
    {
        _collection = collection;
    }

    public void Refresh()
    {
        var all = _collection.GetAll();

        //repartition groupe
        var groups = all
            .GroupBy(c => string.IsNullOrWhiteSpace(c.Group) ? "Autre" : c.Group)
            .OrderByDescending(g => g.Count())
            .ToList();

        GroupSeries = groups
            .Select((g, i) => (ISeries)new PieSeries<int>
            {
                Values = [g.Count()],
                Name = $"{g.Key} ({g.Count()})",
                Fill = new SolidColorPaint(Palette[i % Palette.Length]),
                InnerRadius = 60,
            })
            .ToArray();

        //nombre de personnages par note
        var counts = Enumerable.Range(1, 5)
            .Select(r => all.Count(c => c.Rating == r))
            .ToArray();

        RatingSeries =
        [
            new ColumnSeries<int>
            {
                Values = counts,
                Name = "Personnages",
                Fill = new LinearGradientPaint(
                    new[] { SKColor.Parse("#e94560"), SKColor.Parse("#533483") },
                    new(0.5f, 0f), new(0.5f, 1f)),
                Stroke = null,
                MaxBarWidth = 40,
            }
        ];

        RatingXAxes =
        [
            new Axis
            {
                Labels = ["Note 1", "Note 2", "Note 3", "Note 4", "Note 5"],
                LabelsPaint = new SolidColorPaint(SKColor.Parse("#a0a0b0")),
                TicksPaint = new SolidColorPaint(SKColor.Parse("#a0a0b0")),
            }
        ];

        RatingYAxes =
        [
            new Axis
            {
                MinLimit = 0,
                LabelsPaint = new SolidColorPaint(SKColor.Parse("#a0a0b0")),
                TicksPaint = new SolidColorPaint(SKColor.Parse("#a0a0b0")),
                SeparatorsPaint = new SolidColorPaint(SKColor.Parse("#1e2a45")),
            }
        ];

        OnPropertyChanged(nameof(GroupSeries));
        OnPropertyChanged(nameof(RatingSeries));
        OnPropertyChanged(nameof(RatingXAxes));
        OnPropertyChanged(nameof(RatingYAxes));
    }
}
