namespace Corruption.Core;

/// A birth, kept for the Profile's family record.
public sealed class BirthRecord
{
    public DateTime BornUtc { get; set; }
    public DateTime ConceivedUtc { get; set; }

    /// The father as `Name@World`.
    public string FatherKey { get; set; } = "";

    /// The children born, one or two. Empty for a birth from before children were kept, which was one child.
    public List<ChildRecord> Children { get; set; } = [];

    [System.Text.Json.Serialization.JsonIgnore]
    public int ChildCount => Math.Max(1, Children.Count);
}

/// One character's opt-in pregnancy: roles, cycle and any pregnancy, all as timestamps so offline time counts.
/// Stored in the save.
public sealed class PregnancyState
{
    public bool Enabled { get; set; }
    public bool CanCarry { get; set; }
    public bool CanBreed { get; set; }

    /// The player's own conception chance multiplier from Settings, 0.1 to 5. 1 is the normal chance.
    public double ChanceFactor { get; set; } = 1;

    /// "Partners without Corruption can get me pregnant": a partner with no body tag counts as able to breed.
    public bool AllowUntaggedBreeders { get; set; }

    /// "Anal creampies can get me pregnant": a creampie in the ass rolls for conception as one in the pussy does.
    public bool AnalCanConceive { get; set; }

    /// Day 1 of the current cycle.
    public DateTime CycleStartUtc { get; set; }

    /// Set while pregnant.
    public DateTime? ConceivedUtc { get; set; }
    public DateTime? DueUtc { get; set; }

    /// The father as `Name@World`, while pregnant.
    public string? FatherKey { get; set; }

    /// When the pregnancy was confirmed, by a test or by showing. Null while it's still secret.
    public DateTime? ConfirmedUtc { get; set; }

    /// What started the pregnancy: "scene" or the name of the plugin whose Breed did.
    public string? ConceivedSource { get; set; }

    /// The save format, for one-time migrations. 0 is a save from before pregnancies could be secret.
    public int Version { get; set; }

    /// After a birth, until this time. Default when not recovering.
    public DateTime RecoveryUntilUtc { get; set; }

    public int Conceptions { get; set; }
    public int Births { get; set; }

    /// Every birth, oldest first.
    public List<BirthRecord> BirthLog { get; set; } = [];

    /// Times this player was told they fathered a child.
    public int Fathered { get; set; }

    /// The children of the current pregnancy, rolled at conception and shown from the birth. Null when not pregnant, or
    /// for a pregnancy from before children were kept, which is one child.
    public List<ChildRecord>? Expecting { get; set; }

    /// Children born, counting each twin.
    [System.Text.Json.Serialization.JsonIgnore]
    public int ChildrenBorn => BirthLog.Sum(b => b.ChildCount);

    /// Children each carrier's pregnancy was credited to this player for, while those carriers stay pregnant.
    public Dictionary<string, int> ToldChildren { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// "Lactation after a birth" and "Show milk through Slappy & Grabby", from Settings.
    public bool LactationEnabled { get; set; } = true;
    public bool ShowMilk { get; set; } = true;

    /// Who else may milk this character.
    public MilkConsent MilkedBy { get; set; } = MilkConsent.Partners;

    /// Whether milking by hand has Slappy & Grabby put the hands on the chest for a moment.
    public bool GropeOnMilk { get; set; } = true;

    /// Lactation: the birth it started from, when it ends, and when the milk was last emptied, which the level counts
    /// from. All default when not lactating.
    public DateTime LactationStartUtc { get; set; }
    public DateTime LactatingUntilUtc { get; set; }
    public DateTime MilkEmptiedUtc { get; set; }

    /// The UTC day lactation was last looked at, and the last day with a milking in it.
    public string MilkDay { get; set; } = "";
    public string LastMilkedDay { get; set; } = "";

    /// A day ended full and unmilked: arousal builds slower until the next milking.
    public bool Aching { get; set; }

    /// Times milked, times a partner was milked in a scene with this player, and who milked this player last.
    public int Milkings { get; set; }
    public int MilkingsGiven { get; set; }
    public string? LastMilkedBy { get; set; }

    /// Today's craving while pregnant.
    public string CravingDay { get; set; } = "";
    public CravingKind? Craving { get; set; }
    public bool CravingMet { get; set; }
    public bool Unsatisfied { get; set; }

    /// Scene time toward a "ten minutes" craving today.
    public double CravingSeconds { get; set; }

    /// Carriers this player has been told they fathered, while those carriers stay pregnant.
    public HashSet<string> ToldFather { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// The chosen look per trimester, keyed First, Second and Third.
    public Dictionary<string, TierVisual> Visuals { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
