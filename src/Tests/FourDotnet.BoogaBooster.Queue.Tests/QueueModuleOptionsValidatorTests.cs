using FourDotnet.BoogaBooster.IntegrationMessages;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace FourDotnet.BoogaBooster.Queue.Tests;

/// <summary>
/// Covers the start-up validation of the happiness tuning in
/// <see cref="QueueModuleOptions"/>: both durations must be positive.
/// </summary>
public class QueueModuleOptionsValidatorTests
{
    private static readonly QueueModuleOptionsValidator Validator = new();

    [Fact]
    public void Defaults_AreFiveAndTenMinutes_AndValid()
    {
        var options = new QueueModuleOptions();

        Assert.Equal(TimeSpan.FromMinutes(5), options.HappinessGracePeriod);
        Assert.Equal(TimeSpan.FromMinutes(10), options.HappinessDecayTimeConstant);
        Assert.True(Validator.Validate(name: null, options).Succeeded);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(-60)]
    public void NegativeGracePeriod_Fails(int seconds)
    {
        var options = new QueueModuleOptions { HappinessGracePeriod = TimeSpan.FromSeconds(seconds) };

        var result = Validator.Validate(name: null, options);

        Assert.True(result.Failed);
        Assert.Contains(nameof(QueueModuleOptions.HappinessGracePeriod), result.FailureMessage);
    }

    [Fact]
    public void ZeroGracePeriod_IsAllowed()
    {
        // Zero means waiting erodes happiness from the first moment — QueueHappiness
        // supports it, so the options agree.
        var options = new QueueModuleOptions { HappinessGracePeriod = TimeSpan.Zero };

        Assert.True(Validator.Validate(name: null, options).Succeeded);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-60)]
    public void NonPositiveDecayTimeConstant_Fails(int seconds)
    {
        var options = new QueueModuleOptions { HappinessDecayTimeConstant = TimeSpan.FromSeconds(seconds) };

        var result = Validator.Validate(name: null, options);

        Assert.True(result.Failed);
        Assert.Contains(nameof(QueueModuleOptions.HappinessDecayTimeConstant), result.FailureMessage);
    }

    [Fact]
    public void BothInvalid_ReportsBothFailures()
    {
        var options = new QueueModuleOptions
        {
            HappinessGracePeriod = TimeSpan.FromSeconds(-1),
            HappinessDecayTimeConstant = TimeSpan.Zero,
        };

        var result = Validator.Validate(name: null, options);

        Assert.True(result.Failed);
        Assert.NotNull(result.Failures);
        Assert.Equal(2, result.Failures.Count());
    }

    [Fact]
    public void AddQueueModule_RejectsAnInvalidDecayTimeConstantFromConfiguration()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration[$"{QueueModuleOptions.SectionName}:{nameof(QueueModuleOptions.HappinessDecayTimeConstant)}"] = "00:00:00";
        builder.Services.AddSingleton(new Mock<IIntegrationEventPublisher>().Object);
        builder.AddQueueModule();
        using var provider = builder.Services.BuildServiceProvider();

        Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<QueueModuleOptions>>().Value);
    }
}
