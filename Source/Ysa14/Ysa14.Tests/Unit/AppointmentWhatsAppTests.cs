using Ysa14.Business.Services;
using Ysa14.Data.Models.YSA;
using Xunit;

namespace Ysa14.Tests.Unit;

/// <summary>The appointment reminder sent from Citas: its template, its variables and its number.</summary>
public class AppointmentWhatsAppTests
{
    [Fact]
    public void When_InSpanish_With12HourClock()
    {
        Assert.Equal("martes 15 de diciembre a las 7:45 p. m.", AppointmentWhatsApp.When(new DateTime(2026, 12, 15), new TimeSpan(19, 45, 0)));
        Assert.Equal("domingo 20 de diciembre a las 12:05 p. m.", AppointmentWhatsApp.When(new DateTime(2026, 12, 20), new TimeSpan(12, 5, 0)));
        Assert.Equal("domingo 20 de diciembre a las 9:00 a. m.", AppointmentWhatsApp.When(new DateTime(2026, 12, 20), new TimeSpan(9, 0, 0)));
    }

    [Fact]
    public void Goals_OneLine_WithoutListMarks()
    {
        Assert.Equal("Leer el Libro de Mormón; Ir al templo cada mes; Orar",
            AppointmentWhatsApp.Goals("- Leer el **Libro de Mormón**\n\n2. Ir al templo cada mes;\r\n* [ ] Orar\n   "));
        Assert.Equal("", AppointmentWhatsApp.Goals(" \n "));
        Assert.Equal(AppointmentWhatsApp.GoalsMax, AppointmentWhatsApp.Goals(new string('x', 2000)).Length);
    }

    [Fact]
    public void Message_PicksTheTemplateWithGoalsOnlyWhenThereAreGoals()
    {
        var o = new WhatsAppOptions();
        var (t1, p1) = AppointmentWhatsApp.Message(o, "Ana", "con el obispo", "lunes", null);
        Assert.Equal("cita_recordatorio", t1);
        Assert.Equal(["Ana", "con el obispo", "lunes"], p1);
        var (t2, p2) = AppointmentWhatsApp.Message(o, "Ana", "con el obispo", "lunes", "Orar");
        Assert.Equal("cita_recordatorio_metas", t2);
        Assert.Equal(4, p2.Count);
    }

    [Fact]
    public void FirstName_AndPhone()
    {
        var m = new Member { GivenNames = "Bryan Josue", PreferredName = "", Phone = "(801) 555-0101", PhoneE164 = "+18015550101" };
        Assert.Equal("Bryan", AppointmentWhatsApp.FirstName(m, null));
        Assert.Equal("Luz", AppointmentWhatsApp.FirstName(null, " Luz Pérez"));
        Assert.Equal("+18015550101", AppointmentWhatsApp.PhoneOf(new Appointment(), m));
        Assert.Equal("+13855550123", AppointmentWhatsApp.PhoneOf(new Appointment { ContactPhone = "385-555-0123" }, m));
        Assert.Null(AppointmentWhatsApp.PhoneOf(new Appointment { ContactPhone = "12" }, m));
        Assert.Equal("con el hermano Juan Pérez", AppointmentWhatsApp.WithWhom("Juan Pérez"));
        Assert.Equal("•••• 0101", AppointmentWhatsApp.Masked("+18015550101"));
    }
}
