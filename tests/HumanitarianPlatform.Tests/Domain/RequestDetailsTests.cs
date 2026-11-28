using HumanitarianPlatform.Domain;
using HumanitarianPlatform.Domain.Common;

namespace HumanitarianPlatform.Tests.Domain;

public class RequestDetailsTests
{
    [Fact]
    public void A_request_affects_one_person_unless_told_otherwise()
    {
        var request = new AssistanceRequest(Guid.NewGuid(), Guid.NewGuid(), RequestCategory.Food, UrgencyLevel.Low,
            "Some help please", null, null, null);

        Assert.Equal(1, request.PeopleAffected);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10001)]
    public void The_number_of_people_must_be_between_1_and_10000(int people)
    {
        Assert.Throws<DomainException>(() => new AssistanceRequest(Guid.NewGuid(), Guid.NewGuid(),
            RequestCategory.Food, UrgencyLevel.Low, "Some help please", null, null, null, people));
    }
}
