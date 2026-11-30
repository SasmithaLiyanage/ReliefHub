using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Strategies;

/// <summary>
/// Strategy pattern: evaluates donations and allocations for suspicious patterns
/// (unusual amounts, rapid repeat submissions, and mismatched totals) to flag them for human review.
/// </summary>
public class DonationFlaggingStrategy : IDonationFlaggingStrategy
{
    public const decimal HighSingleDonationThresholdLkr = 1_000_000m;
    public const decimal AnonymousHighDonationThresholdLkr = 500_000m;
    public const int RapidRepeatThreshold = 3;

    public FlagEvaluationResult EvaluateDonation(
        Donation candidate,
        decimal campaignTargetAmount,
        decimal campaignAverageMonetaryAmount,
        int recentDonationsByDonorCount,
        bool isAnonymousDonor)
    {
        var reasons = new List<string>();

        // 1. Unusual amount checks
        if (candidate.Type == DonationType.Monetary && candidate.Amount.HasValue)
        {
            var amount = candidate.Amount.Value;

            if (isAnonymousDonor && amount >= AnonymousHighDonationThresholdLkr)
            {
                reasons.Add($"High-value anonymous monetary donation ({amount:N2} {candidate.Currency}) requires verification.");
            }
            else if (amount >= HighSingleDonationThresholdLkr)
            {
                reasons.Add($"Unusually large single donation ({amount:N2} {candidate.Currency}) exceeds threshold ({HighSingleDonationThresholdLkr:N0}).");
            }

            if (campaignAverageMonetaryAmount > 0m && amount >= campaignAverageMonetaryAmount * 5m && amount >= 250_000m)
            {
                reasons.Add($"Donation amount ({amount:N2}) is >= 5x the campaign average ({campaignAverageMonetaryAmount:N2}).");
            }

            if (campaignTargetAmount > 0m && amount >= campaignTargetAmount * 0.5m)
            {
                reasons.Add($"Single donation represents >= 50% of campaign goal ({campaignTargetAmount:N2}).");
            }
        }

        // 2. Rapid repeat checks (within lookback window passed by service)
        if (recentDonationsByDonorCount >= RapidRepeatThreshold)
        {
            reasons.Add($"Rapid repeat donations detected ({recentDonationsByDonorCount + 1} donations within short window).");
        }

        // 3. Mismatched totals checks
        if (candidate.Type == DonationType.Material && candidate.Items.Count > 0 && candidate.Quantity.HasValue)
        {
            var itemsSum = candidate.Items.Sum(i => i.Quantity);
            if (Math.Abs(itemsSum - candidate.Quantity.Value) > 0.01m)
            {
                reasons.Add($"Mismatched material totals: declared quantity ({candidate.Quantity.Value:N2}) does not match item sum ({itemsSum:N2}).");
            }
        }
        else if (candidate.Type == DonationType.Monetary && candidate.Items.Count > 0)
        {
            reasons.Add("Mismatched donation composition: monetary donation includes material line items.");
        }

        return reasons.Count > 0
            ? new FlagEvaluationResult(true, string.Join(" ", reasons))
            : new FlagEvaluationResult(false, null);
    }

    public FlagEvaluationResult EvaluateAllocation(
        Donation donation,
        decimal alreadyAllocatedForDonation,
        decimal requestedAllocationAmount,
        decimal campaignTotalRaised,
        decimal campaignTotalAllocated,
        ResourceAllocation? linkedResourceAllocation)
    {
        var reasons = new List<string>();

        // 1. Mismatched totals on individual donation
        if (donation.Type == DonationType.Monetary && donation.Amount.HasValue)
        {
            if (alreadyAllocatedForDonation + requestedAllocationAmount > donation.Amount.Value)
            {
                reasons.Add(
                    $"Mismatched allocation total: allocating {requestedAllocationAmount:N2} plus prior {alreadyAllocatedForDonation:N2} exceeds donation amount {donation.Amount.Value:N2}.");
            }
        }

        // 2. Mismatched totals across campaign pool
        if (campaignTotalAllocated + requestedAllocationAmount > campaignTotalRaised)
        {
            reasons.Add(
                $"Mismatched campaign total: cumulative allocations ({campaignTotalAllocated + requestedAllocationAmount:N2}) exceed campaign monetary total raised ({campaignTotalRaised:N2}).");
        }

        // 3. Unusual allocation amount
        if (requestedAllocationAmount >= HighSingleDonationThresholdLkr)
        {
            reasons.Add($"Large single fund allocation ({requestedAllocationAmount:N2}) requires coordinator/officer review.");
        }

        // 4. Propagate existing donation suspicion or verify linked resource allocation mismatch
        if (donation.IsFlagged)
        {
            reasons.Add("Source donation is currently flagged for suspicious activity.");
        }

        if (linkedResourceAllocation != null && linkedResourceAllocation.Quantity <= 0)
        {
            reasons.Add("Linked resource allocation has non-positive quantity.");
        }

        return reasons.Count > 0
            ? new FlagEvaluationResult(true, string.Join(" ", reasons))
            : new FlagEvaluationResult(false, null);
    }
}
