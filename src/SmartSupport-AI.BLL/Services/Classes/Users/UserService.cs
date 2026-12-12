using SmartSupport_AI.BLL.DTOs.Users;
using SmartSupport_AI.BLL.Services.Interfaces.Users;
using SmartSupport_AI.DAL.Entites;
using SmartSupport_AI.DAL.Repositories.Interfaces.Users;

namespace SmartSupport_AI.BLL.Services.Classes.Users
{
    public class UserService : IUserService
    {
        private readonly IUserRepository _userRepository;

        public UserService(IUserRepository userRepository)
        {
            _userRepository = userRepository;
        }

        public async Task<UserProfileDto?> GetProfileAsync(int userId)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(userId);

            var user = await _userRepository.GetByIdAsync(userId);

            return user is null ? null : MapProfile(user);
        }

        public async Task<UserProfileDto?> UpdateFullNameAsync(int userId, string fullName)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(userId);
            ArgumentException.ThrowIfNullOrWhiteSpace(fullName);
            fullName = fullName.Trim();
            if (fullName.Length > UserProfileDto.FullNameMaxLength)
                throw new ArgumentException($"Full name must be {UserProfileDto.FullNameMaxLength} characters or fewer.", nameof(fullName));

            var user = await _userRepository.GetByIdAsync(userId);
            if (user is null) return null;

            user.FullName = fullName;
            await _userRepository.SaveChangesAsync();
            return MapProfile(user);
        }

        public async Task<UserProfileDto?> UpdateProfileAsync(
            int userId,
            UpdateUserProfileDto dto)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(userId);
            ArgumentNullException.ThrowIfNull(dto);

            var fullName = dto.FullName;

            ArgumentException.ThrowIfNullOrWhiteSpace(
                fullName, nameof(dto.FullName));

            fullName = fullName.Trim();

            var phone = dto.Phone?.Trim();

            var user = await _userRepository.GetByIdAsync(userId);

            if (user is null)
            {
                return null;
            }

            user.FullName = fullName;
            user.PhoneNumber = string.IsNullOrEmpty(phone) ? null : phone;

            await _userRepository.SaveChangesAsync();

            return MapProfile(user);
        }

        private static UserProfileDto MapProfile(User user) =>
            new()
            {
                UserId = user.Id,
                FullName = user.FullName,
                Email = user.Email ?? string.Empty,
                Phone = user.PhoneNumber,
                CreatedAt = user.CreatedAt
            };
    }
}
