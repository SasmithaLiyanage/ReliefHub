using ReliefHub.Application.Common;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Services.Requests;

/// <summary>
/// State Machine pattern: Enforces strictly allowed status transitions
/// and role-based permissions for assistance requests.
/// Invalid transitions produce a 409 Conflict.
/// </summary>
public class RequestStateMachine : IRequestStateMachine
{
    private static readonly Dictionary<RequestStatus, HashSet<RequestStatus>> AllowedStaffTransitions = new()
    {
        [RequestStatus.Submitted] = new() { RequestStatus.UnderReview, RequestStatus.Closed, RequestStatus.Rejected },
        [RequestStatus.UnderReview] = new() { RequestStatus.Verified, RequestStatus.Rejected, RequestStatus.Closed, RequestStatus.Merged },
        [RequestStatus.Verified] = new() { RequestStatus.Approved, RequestStatus.Rejected, RequestStatus.Merged, RequestStatus.Closed },
        [RequestStatus.Approved] = new() { RequestStatus.Allocated, RequestStatus.Escalated, RequestStatus.Merged, RequestStatus.Closed, RequestStatus.Rejected },
        [RequestStatus.Allocated] = new() { RequestStatus.Dispatched, RequestStatus.Escalated, RequestStatus.Merged, RequestStatus.Closed, RequestStatus.Rejected },
        [RequestStatus.Dispatched] = new() { RequestStatus.Delivered, RequestStatus.Closed, RequestStatus.Escalated },
        [RequestStatus.Escalated] = new() { RequestStatus.Approved, RequestStatus.Allocated, RequestStatus.Dispatched, RequestStatus.Closed, RequestStatus.Merged },
        [RequestStatus.Delivered] = new() { RequestStatus.Closed },
        [RequestStatus.Closed] = new(),
        [RequestStatus.Rejected] = new(),
        [RequestStatus.Merged] = new()
    };

    public void ValidateTransition(RequestStatus current, RequestStatus target, UserRole actorRole, bool isOwner)
    {
        if (current == target)
            return;

        // Citizen rule: Citizen may ONLY cancel their own request when it is still in Submitted status
        if (actorRole == UserRole.Citizen)
        {
            if (!isOwner)
                throw new AppException(403, "Citizens may only modify their own requests.");

            if (current == RequestStatus.Submitted && (target == RequestStatus.Closed || target == RequestStatus.Rejected))
                return;

            throw new AppException(409, $"Citizens cannot transition a request from {current} to {target}.");
        }

        // Staff roles
        if (!AllowedStaffTransitions.TryGetValue(current, out var allowed) || !allowed.Contains(target))
        {
            throw new AppException(409, $"Invalid request status transition from {current} to {target}.");
        }
    }

    public IReadOnlySet<RequestStatus> GetAllowedTransitions(RequestStatus current, UserRole actorRole, bool isOwner)
    {
        if (actorRole == UserRole.Citizen)
        {
            if (isOwner && current == RequestStatus.Submitted)
                return new HashSet<RequestStatus> { RequestStatus.Closed, RequestStatus.Rejected };

            return new HashSet<RequestStatus>();
        }

        return AllowedStaffTransitions.TryGetValue(current, out var allowed)
            ? allowed
            : new HashSet<RequestStatus>();
    }
}
