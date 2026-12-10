using NLDMAP.Application.Administration;

namespace NLDMAP.Application.Accounts;

public interface IAccountLifecycle
{
    Task ChangeOwnPasswordAsync(ActorSession actor, string currentPassword, string newPassword);
    Task AcceptInvitationAsync(string token, string password);
    Task RequestPasswordResetAsync(string email);
    Task ResetPasswordAsync(string email, string token, string password);
}
