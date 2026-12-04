using Car.Application.Notifications;

namespace Car.Api.Tests;

public class EmailBodyTests
{
    [Fact]
    public void Body_names_the_car_and_keeps_the_description_out()
    {
        var payload = """
            {"carNumber":"CAR-2026-0025","title":"Torque <check>","severity":"High","status":"Open","dueDate":"2026-12-11","whatChanged":"Opened","link":"http://localhost:4202/cars/1","description":"secret cause","rootCause":"secret"}
            """;

        var (subject, html) = EmailBody.FromPayload(payload, "Opened");

        Assert.Equal("CAR CAR-2026-0025: Opened", subject);
        Assert.Contains("Torque &lt;check&gt;", html);
        Assert.Contains("http://localhost:4202/cars/1", html);
        Assert.DoesNotContain("secret", html);
    }

    [Fact]
    public void A_link_that_is_not_http_is_left_out()
    {
        var payload = """{"carNumber":"CAR-2026-0001","title":"Scratch","link":"javascript:alert(1)"}""";

        var (_, html) = EmailBody.FromPayload(payload, "Closed");

        Assert.DoesNotContain("javascript", html);
        Assert.DoesNotContain("Open this CAR", html);
    }
}
