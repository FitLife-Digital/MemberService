using MemberService.Domain;
using MemberService.Dtos;
using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace MemberService.Tests.Validation;

// Validation tests: the request DTOs are positional records, so the
// DataAnnotations sit on the constructor parameters. [ApiController] model
// validation reads them there and returns 400 before the controller runs;
// these tests apply the same attributes to each value.
[TestClass]
public class RequestValidationTests
{
    private static List<string> Invalid(object model)
    {
        var failed = new List<string>();
        var ctor = model.GetType().GetConstructors().OrderByDescending(c => c.GetParameters().Length).First();

        foreach (var parameter in ctor.GetParameters())
        {
            var value = model.GetType().GetProperty(parameter.Name!)!.GetValue(model);
            var attributes = parameter.GetCustomAttributes<ValidationAttribute>();
            var context = new ValidationContext(model) { MemberName = parameter.Name };

            if (!Validator.TryValidateValue(value!, context, new List<ValidationResult>(), attributes))
                failed.Add(parameter.Name!);
        }

        return failed;
    }

    private static CreateMemberRequest ValidCreate() => new("Anna", "Jensen", "anna@example.com", null, null);

    [TestMethod]
    public void CreateRequest_Valid_ShouldPass()
    {
        Assert.IsEmpty(Invalid(ValidCreate()));
    }

    [TestMethod]
    public void CreateRequest_MissingFirstName_ShouldFail()
    {
        CollectionAssert.Contains(Invalid(ValidCreate() with { FirstName = "" }), "FirstName");
    }

    [TestMethod]
    public void CreateRequest_MissingLastName_ShouldFail()
    {
        CollectionAssert.Contains(Invalid(ValidCreate() with { LastName = "" }), "LastName");
    }

    [TestMethod]
    public void CreateRequest_InvalidEmail_ShouldFail()
    {
        CollectionAssert.Contains(Invalid(ValidCreate() with { Email = "not-an-email" }), "Email");
    }

    [TestMethod]
    public void CreateRequest_NameOver100Characters_ShouldFail()
    {
        CollectionAssert.AreEqual(new[] { "FirstName" }, Invalid(ValidCreate() with { FirstName = new string('a', 101) }));
    }

    [TestMethod]
    public void CreateRequest_PhoneAndHomeCenter_ShouldBeOptional()
    {
        Assert.IsEmpty(Invalid(ValidCreate() with { Phone = null, HomeCenter = null }));
    }

    [TestMethod]
    public void UpdateRequest_Valid_ShouldPass()
    {
        Assert.IsEmpty(Invalid(new UpdateMemberRequest("Bo", "Hansen", "bo@example.com", null, null)));
    }

    [TestMethod]
    public void UpdateRequest_MissingEmail_ShouldFail()
    {
        CollectionAssert.Contains(Invalid(new UpdateMemberRequest("Bo", "Hansen", "", null, null)), "Email");
    }

    [TestMethod]
    public void StatusRequest_MissingStatus_ShouldFail()
    {
        CollectionAssert.AreEqual(new[] { "Status" }, Invalid(new UpdateMembershipStatusRequest(null)));
    }

    [TestMethod]
    public void StatusRequest_WithStatus_ShouldPass()
    {
        Assert.IsEmpty(Invalid(new UpdateMembershipStatusRequest(MembershipStatus.Paused)));
    }
}
