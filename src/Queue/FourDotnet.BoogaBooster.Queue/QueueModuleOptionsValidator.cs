using Microsoft.Extensions.Options;

namespace FourDotnet.BoogaBooster.Queue;

/// <summary>
/// Validates the <see cref="QueueModuleOptions"/> happiness tuning at start-up, so a
/// misconfigured grace period or decay time constant fails the host fast instead of
/// surfacing later as an exception on every queue read.
/// </summary>
internal sealed class QueueModuleOptionsValidator : IValidateOptions<QueueModuleOptions>
{
    public ValidateOptionsResult Validate(string? name, QueueModuleOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        List<string>? failures = null;

        if (options.HappinessGracePeriod < TimeSpan.Zero)
        {
            (failures ??= []).Add(
                $"{nameof(QueueModuleOptions.HappinessGracePeriod)} cannot be negative (was {options.HappinessGracePeriod}).");
        }

        if (options.HappinessDecayTimeConstant <= TimeSpan.Zero)
        {
            (failures ??= []).Add(
                $"{nameof(QueueModuleOptions.HappinessDecayTimeConstant)} must be positive (was {options.HappinessDecayTimeConstant}).");
        }

        return failures is null ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
