using Medaigency.Routing.Domain;
using Medaigency.Routing.Infrastructure;

namespace Medaigency.Routing.UnitTests;

public sealed class ClassifierTests
{
    private static readonly RuleBasedClassifier Classifier = new(Path.Combine(AppContext.BaseDirectory, "classification-rules.json"));

    [Theory]
    [InlineData("حريق في عمارة سكنية في نابلس، دخان كثيف", "fire")]
    [InlineData("Fire and thick smoke in a residential building", "fire")]
    [InlineData("حادث سير بين سيارتين على مدخل الخليل", "road-crash")]
    [InlineData("انهيار مبنى وعالقين تحت الانقاض", "building-collapse")]
    [InlineData("تسرب غاز في مطبخ مطعم", "hazmat")]
    [InlineData("A stray dog is injured on the road", "animal-rescue")]
    public void Reports_get_the_expected_type(string text, string expected) =>
        Assert.Equal(expected, Classifier.Classify(text).IncidentType);

    [Fact]
    public void A_fire_asks_for_fire_and_rescue_and_injuries_add_medical_care()
    {
        var classification = Classifier.Classify("حريق في منزل ويوجد مصابين");

        Assert.Equal(["FireAndRescue", "AmbulanceTransport", "MedicalEmergency", "HospitalBeds"], classification.NeededCapabilities);
        Assert.Contains("حريق", classification.MatchedTerms);
        Assert.Equal("simulation-v1", classification.Model);
    }

    [Fact]
    public void A_word_inside_a_longer_term_counts_only_for_the_longer_term()
    {
        // "نار" (fire) is part of "إطلاق نار" (shooting).
        Assert.Equal("security", Classifier.Classify("إطلاق نار قرب مدخل القرية").IncidentType);
        Assert.DoesNotContain("RoadAndPolice", Classifier.Classify("Heart attack at home, he is unconscious").NeededCapabilities);
    }

    [Fact]
    public void Children_or_trapped_people_raise_the_severity()
    {
        Assert.Equal(Severity.High, Classifier.Classify("حريق في مخزن").Severity);
        Assert.Equal(Severity.Critical, Classifier.Classify("حريق في مدرسة وفيها اطفال").Severity);
    }

    [Fact]
    public void Many_casualties_written_in_arabic_digits_raise_severity_and_ask_for_beds()
    {
        var classification = Classifier.Classify("تصادم حافلة، ١٢ مصاب");

        Assert.Equal(Severity.Critical, classification.Severity);
        Assert.Contains("HospitalBeds", classification.NeededCapabilities);
    }

    [Fact]
    public void Short_words_match_only_whole_words()
    {
        // "دمار" (destruction) must not match "دم" (blood).
        Assert.DoesNotContain("Blood", Classifier.Classify("دمار في الشارع بعد حريق").NeededCapabilities);
        Assert.Contains("Blood", Classifier.Classify("المستشفى بحاجة الى الدم").NeededCapabilities);
    }

    [Fact]
    public void The_demo_reports_classify_as_the_demo_script_says()
    {
        var arabic = Classifier.Classify("حريق في عمارة سكنية. حريق في الطابق الثالث ودخان كثيف، يوجد أطفال عالقين ومصابين");
        var english = Classifier.Classify("Car accident. Car accident with a bus, 6 injured");

        Assert.Equal(("fire", Severity.Critical), (arabic.IncidentType, arabic.Severity));
        Assert.Equal(["FireAndRescue", "AmbulanceTransport", "MedicalEmergency", "HospitalBeds"], arabic.NeededCapabilities);
        Assert.Equal(("road-crash", Severity.Critical), (english.IncidentType, english.Severity));
        Assert.Contains("HospitalBeds", english.NeededCapabilities);
        Assert.False(arabic.NeedsReview);
    }

    [Fact]
    public void Unknown_text_needs_review_and_routes_nowhere()
    {
        var classification = Classifier.Classify("مرحبا كيف الحال");

        Assert.Equal("unknown", classification.IncidentType);
        Assert.True(classification.NeedsReview);
        Assert.Empty(classification.NeededCapabilities);
    }

    [Fact]
    public void Arabic_is_normalised()
    {
        Assert.Equal("اسعاف مستشفي", RuleBasedClassifier.Normalize("إسعاف مستشفى"));
        Assert.Equal("12", RuleBasedClassifier.Normalize("١٢"));
    }
}
