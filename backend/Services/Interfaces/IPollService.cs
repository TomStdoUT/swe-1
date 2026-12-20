using PollSystem.Models.Common;
using PollSystem.Models.DTOs;
using PollSystem.Models.Entities;

namespace PollSystem.Services.Interfaces
{
    public interface IPollService
    {
        Task<IEnumerable<PollFeedDto>> GetFeedForUserAsync(string? username, string? tag = null);
        Task<Poll> CreatePollAsync(Guid creatorId, PollCreateDto dto);
        Task<(int remainingPoints, bool isEarlyBird)> CastVoteAsync(Guid pollId, Guid userId, VoteDto dto);
        Task<OperationResult<Poll>> BoostPollAsync(Guid pollId, Guid userId);
        Task DeletePollAsync(Guid pollId, Guid requestingUserId);
        Task<Comment> AddCommentAsync(Guid pollId, Guid authorId, string authorName, string content);
        Task ResolveClosedPollsAsync();
        Task EnsureDailyQuestionAsync();
    }
}
