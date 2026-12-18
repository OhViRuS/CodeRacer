using CodeRacer.Server.Dtos;
using CodeRacer.Server.Models;

namespace CodeRacer.Server.Extensions;

public static class UserExtensions
{
    /// <summary>Maps a <see cref="User"/> to its public DTO without the email address.</summary>
    public static PublicUserDto ToPublicDto(this User user) =>
        new(user.Id, user.UserName, user.CreatedAt);
}
