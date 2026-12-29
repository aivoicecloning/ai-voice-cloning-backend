using System.ComponentModel.DataAnnotations;

namespace VoiceCloning.Api.Contracts;

/// <param name="Email">Where the confirmation goes.</param>
public sealed record WithdrawalRequest([Required, MaxLength(200)] string Name, [Required, MaxLength(320)] string Email);
