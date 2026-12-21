using Ysa14.Business.Services;
using Ysa14.Data.Models.YSA;
using Ysa14.WebApi.Host.Services;
using Xunit;

namespace Ysa14.Tests.Unit;

/// <summary>The weekly WhatsApp reminder's message: what goes in the template's variables, and to which number.</summary>
public class MentorshipRemindersTests
{
    [Fact]
    public void Parameters_FirstName_Count_AndAtMostSixGoals()
    {
        var p = MentorshipReminders.Parameters("  Ana  María López ",
            ["Leer\nAlma 32", "Orar\tcada día", "Ir al templo", "Servir", "Ayunar", "Diezmo", "Seminario"]);
        Assert.Equal(["Ana", "7", "Leer Alma 32; Orar cada día; Ir al templo; Servir; Ayunar; Diezmo; y 1 más"], p);
    }

    [Fact]
    public void Goals_CitasGoalsBoxFirst_ThenProgramGoals_WithoutRepeats()
    {
        var citas = "- **Leer el BOM 15 minutos** todos los días\n\n2. Ir al templo;\n";
        var goals = MentorshipReminders.Goals(citas, ["Ir al templo", "Preparar papeles"]);
        Assert.Equal(["Leer el BOM 15 minutos todos los días", "Ir al templo", "Preparar papeles"], goals);
        Assert.Equal(["Preparar papeles"], MentorshipReminders.Goals(null, ["Preparar papeles"]));
        Assert.Equal(["Orar"], MentorshipReminders.Goals("* Orar", []));
        Assert.Empty(MentorshipReminders.Goals("  \n ", []));
    }

    [Fact]
    public void Parameters_DropAGoalsOwnFinalPeriod()
    {
        Assert.Equal("Leer el BOM 15 minutos todos los días; Orar",
            MentorshipReminders.Parameters("Andres", ["Leer el BOM 15 minutos todos los días.", "Orar..."])[2]);
    }

    [Fact]
    public void Parameters_WithoutAName_StillGreets()
    {
        Assert.Equal("hola", MentorshipReminders.Parameters("", ["Meta"])[0]);
    }

    [Fact]
    public void Clean_CollapsesSpaces_AndCuts()
    {
        Assert.Equal("a b c", MentorshipReminders.Clean(" a\r\n\n b     c ", 50));
        var cut = MentorshipReminders.Clean(new string('x', 100), 10);
        Assert.Equal(10, cut.Length);
        Assert.EndsWith("…", cut);
    }

    [Fact]
    public void PhoneOf_ProgramPhoneFirst_ThenTheMember()
    {
        var member = new Member { GivenNames = "Ana", Surnames = "López", Phone = "(801) 555-0101", PhoneE164 = "+18015550101" };
        Assert.Equal("+13855550123", MentorshipReminders.PhoneOf(new MentorshipPerson { Phone = "385-555-0123" }, member));
        Assert.Equal("+18015550101", MentorshipReminders.PhoneOf(new MentorshipPerson(), member));
        // A typed number that is not one is not replaced by the member's: the person should fix it.
        Assert.Null(MentorshipReminders.PhoneOf(new MentorshipPerson { Phone = "12" }, member));
        Assert.Null(MentorshipReminders.PhoneOf(new MentorshipPerson(), null));
    }

    [Fact]
    public void MetaErrors_AreReadable()
    {
        Assert.Equal("(131026) Message undeliverable: The recipient is not on WhatsApp",
            WhatsAppCloudSender.TryError("""{"error":{"message":"Message undeliverable","type":"OAuthException","code":131026,"error_data":{"details":"The recipient is not on WhatsApp"}}}"""));
        Assert.Null(WhatsAppCloudSender.TryError("not json"));
    }
}
