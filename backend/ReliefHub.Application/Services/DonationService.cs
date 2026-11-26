using ReliefHub.Application.Common;
using ReliefHub.Application.DTOs.Donations;
using ReliefHub.Application.Events;
using ReliefHub.Application.Interfaces;
using ReliefHub.Domain.Entities;
using ReliefHub.Domain.Enums;

namespace ReliefHub.Application.Services;

/// <summary>
/// Application service managing donor registration, fundraising campaigns, idempotent donations,
/// suspicious activity flagging (Strategy pattern), fund allocations, expenditures, and public transparency.
/// </summary>
public class DonationService : IDonationService
{
    private readonly IDonorRepository _donors;
    private readonly ICampaignRepository _campaigns;
    private readonly IDonationRepository _donations;
    private readonly IAdminRepository _adminRepo;
    private readonly IUserRepository _users;
    private readonly IPaymentGateway _paymentGateway;
    private readonly IDonationFlaggingStrategy _flaggingStrategy;
    private readonly IAuditService _audit;
    private readonly IDomainEventPublisher _events;
    private readonly IUnitOfWork _uow;

    public DonationService(
        IDonorRepository donors,
        ICampaignRepository campaigns,
        IDonationRepository donations,
        IAdminRepository adminRepo,
        IUserRepository users,
        IPaymentGateway paymentGateway,
        IDonationFlaggingStrategy flaggingStrategy,
        IAuditService audit,
        IDomainEventPublisher events,
        IUnitOfWork uow)
    {
        _donors = donors;
        _campaigns = campaigns;
        _donations = donations;
        _adminRepo = adminRepo;
        _users = users;
        _paymentGateway = paymentGateway;
        _flaggingStrategy = flaggingStrategy;
        _audit = audit;
        _events = events;
        _uow = uow;
    }

    public async Task<DonorDto> RegisterDonorAsync(Guid actorId, RegisterDonorRequest req, string? ip, CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureActiveUserAsync(_users, actorId, ct);

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var existingByUser = req.OrganisationId == null && !req.IsAnonymous
                ? await _donors.GetByUserIdAsync(actor.Id, innerCt)
                : null;

            if (existingByUser != null)
                throw new AppException(409, "A donor profile already exists for this user.");

            var donor = new Donor
            {
                UserId = actor.Role == UserRole.DonorOfficer && req.OrganisationId.HasValue ? null : actor.Id,
                OrganisationId = req.OrganisationId,
                DisplayName = req.IsAnonymous ? "Anonymous donor" : req.DisplayName.Trim(),
                Email = req.IsAnonymous ? null : (req.Email?.Trim() ?? actor.Email),
                IsAnonymous = req.IsAnonymous,
                CreatedAtUtc = DateTime.UtcNow
            };

            await _donors.AddAsync(donor, innerCt);
            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "DONOR_REGISTERED", "Donor", donor.Id.ToString(),
                $"Registered donor '{donor.DisplayName}' (Anonymous={donor.IsAnonymous}).",
                ip: ip, ct: innerCt);
            await _uow.SaveChangesAsync(innerCt);

            return MapDonor(donor);
        }, ct);
    }

    public async Task<PagedResult<DonorDto>> ListDonorsAsync(string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps) = PaginationHelper.Normalize(page, pageSize);
        var all = await _donors.ListAsync(ct);

        IEnumerable<Donor> filtered = all;
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            filtered = filtered.Where(d =>
                d.DisplayName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (d.Email?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        var list = filtered.OrderByDescending(d => d.CreatedAtUtc).ToList();
        var items = list.Skip((p - 1) * ps).Take(ps).Select(MapDonor).ToList();
        return new PagedResult<DonorDto>(items, list.Count, p, ps);
    }

    public async Task<PagedResult<DonationCampaignDto>> ListCampaignsAsync(CampaignFilterQuery query, CancellationToken ct = default)
    {
        var (p, ps) = PaginationHelper.Normalize(query.Page, query.PageSize);
        var allCampaigns = await _campaigns.ListAsync(ct);
        var allDonations = await _donations.ListAsync(ct);

        IEnumerable<Campaign> filtered = allCampaigns;
        if (query.CrisisEventId.HasValue)
            filtered = filtered.Where(c => c.CrisisEventId == query.CrisisEventId.Value);
        if (query.Status.HasValue)
            filtered = filtered.Where(c => c.Status == query.Status.Value);
        if (query.ActiveOnly == true)
            filtered = filtered.Where(c => c.Status == CampaignStatus.Active);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            filtered = filtered.Where(c =>
                c.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                c.Description.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var donationsByCampaign = allDonations
            .GroupBy(d => d.CampaignId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var dtos = filtered.Select(c =>
        {
            donationsByCampaign.TryGetValue(c.Id, out var cDonations);
            return MapCampaign(c, cDonations);
        }).ToList();

        var desc = string.Equals(query.SortDir, "desc", StringComparison.OrdinalIgnoreCase);
        IEnumerable<DonationCampaignDto> sorted = (query.SortBy?.ToLowerInvariant()) switch
        {
            "goal" or "goalamount" => desc ? dtos.OrderByDescending(c => c.GoalAmount) : dtos.OrderBy(c => c.GoalAmount),
            "raised" or "raisedamount" => desc ? dtos.OrderByDescending(c => c.RaisedAmount) : dtos.OrderBy(c => c.RaisedAmount),
            "startdate" => desc ? dtos.OrderByDescending(c => c.StartDate) : dtos.OrderBy(c => c.StartDate),
            _ => desc ? dtos.OrderByDescending(c => c.Name) : dtos.OrderBy(c => c.Name)
        };

        var sortedList = sorted.ToList();
        var pageItems = sortedList.Skip((p - 1) * ps).Take(ps).ToList();
        return new PagedResult<DonationCampaignDto>(pageItems, sortedList.Count, p, ps);
    }

    public async Task<DonationCampaignDto> GetCampaignByIdAsync(Guid id, CancellationToken ct = default)
    {
        var campaign = await _campaigns.GetByIdAsync(id, ct)
            ?? throw new AppException(404, "Donation campaign not found.");
        var donations = (await _donations.ListAsync(ct)).Where(d => d.CampaignId == id).ToList();
        return MapCampaign(campaign, donations);
    }

    public async Task<DonationCampaignDto> CreateCampaignAsync(Guid actorId, CreateCampaignRequest req, string? ip, CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.DonorOfficer);

        var crisis = await _adminRepo.GetCrisisByIdAsync(req.CrisisEventId, ct)
            ?? throw new AppException(404, "Crisis event not found.");

        if (req.EndDate.HasValue && req.StartDate.HasValue && req.EndDate.Value < req.StartDate.Value)
            throw new AppException(422, "Campaign end date cannot be earlier than start date.");

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var campaign = new Campaign
            {
                Name = req.Name.Trim(),
                Description = req.Description.Trim(),
                CrisisEventId = crisis.Id,
                TargetAmount = req.GoalAmount,
                Currency = req.Currency.ToUpperInvariant(),
                StartsAtUtc = req.StartDate ?? DateTime.UtcNow,
                EndsAtUtc = req.EndDate,
                Status = req.Status,
                CreatedByUserId = actor.Id
            };

            await _campaigns.AddAsync(campaign, innerCt);
            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "CAMPAIGN_CREATED", "Campaign", campaign.Id.ToString(),
                $"Created campaign '{campaign.Name}' with goal {campaign.TargetAmount:N2} {campaign.Currency}.",
                ip: ip, ct: innerCt);
            await _uow.SaveChangesAsync(innerCt);

            return MapCampaign(campaign, Array.Empty<Donation>());
        }, ct);
    }

    public async Task<DonationCampaignDto> UpdateCampaignAsync(Guid actorId, Guid id, UpdateCampaignRequest req, string? ip, CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.DonorOfficer);

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var campaign = await _campaigns.GetByIdAsync(id, innerCt)
                ?? throw new AppException(404, "Donation campaign not found.");

            var effectiveStart = req.StartDate ?? campaign.StartsAtUtc;
            if (req.EndDate.HasValue && req.EndDate.Value < effectiveStart)
                throw new AppException(422, "Campaign end date cannot be earlier than start date.");

            var oldValue = $"{campaign.Name}|{campaign.TargetAmount}|{campaign.Status}";
            campaign.Name = req.Name.Trim();
            campaign.Description = req.Description.Trim();
            campaign.TargetAmount = req.GoalAmount;
            campaign.StartsAtUtc = effectiveStart;
            campaign.EndsAtUtc = req.EndDate;
            campaign.Status = req.Status;

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "CAMPAIGN_UPDATED", "Campaign", campaign.Id.ToString(),
                $"Updated campaign '{campaign.Name}'.",
                originalValue: oldValue,
                newValue: $"{campaign.Name}|{campaign.TargetAmount}|{campaign.Status}",
                ip: ip, ct: innerCt);
            await _uow.SaveChangesAsync(innerCt);

            var donations = (await _donations.ListAsync(innerCt)).Where(d => d.CampaignId == campaign.Id).ToList();
            return MapCampaign(campaign, donations);
        }, ct);
    }

    public async Task DeleteCampaignAsync(Guid actorId, Guid id, string? ip, CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.DonorOfficer);

        await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var campaign = await _campaigns.GetByIdAsync(id, innerCt)
                ?? throw new AppException(404, "Donation campaign not found.");

            var existingDonations = (await _donations.ListAsync(innerCt)).Any(d => d.CampaignId == id);
            if (existingDonations)
                throw new AppException(409, "Cannot delete a campaign that already has recorded donations.");

            _campaigns.Remove(campaign);
            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "CAMPAIGN_DELETED", "Campaign", campaign.Id.ToString(),
                $"Deleted campaign '{campaign.Name}'.",
                ip: ip, ct: innerCt);
            await _uow.SaveChangesAsync(innerCt);
        }, ct);
    }

    public async Task<PagedResult<DonationDto>> ListDonationsAsync(DonationFilterQuery query, CancellationToken ct = default)
    {
        var (p, ps) = PaginationHelper.Normalize(query.Page, query.PageSize);
        var allDonations = await _donations.ListAsync(ct);
        var campaigns = (await _campaigns.ListAsync(ct)).ToDictionary(c => c.Id);
        var allocations = await _donations.ListAllocationsAsync(ct: ct);
        var allocSums = allocations.GroupBy(a => a.DonationId).ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));

        IEnumerable<Donation> filtered = allDonations;

        if (query.CrisisEventId.HasValue)
        {
            filtered = filtered.Where(d =>
                campaigns.TryGetValue(d.CampaignId, out var c) && c.CrisisEventId == query.CrisisEventId.Value);
        }
        if (query.CampaignId.HasValue)
            filtered = filtered.Where(d => d.CampaignId == query.CampaignId.Value);
        if (query.Suspicious.HasValue)
            filtered = filtered.Where(d => d.IsFlagged == query.Suspicious.Value);
        if (query.Type.HasValue)
            filtered = filtered.Where(d => d.Type == query.Type.Value);
        if (query.Status.HasValue)
            filtered = filtered.Where(d => d.Status == query.Status.Value);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            filtered = filtered.Where(d =>
                d.DonorName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (d.MaterialDescription?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (campaigns.TryGetValue(d.CampaignId, out var c) && c.Name.Contains(term, StringComparison.OrdinalIgnoreCase)));
        }

        var desc = !string.Equals(query.SortDir, "asc", StringComparison.OrdinalIgnoreCase);
        IEnumerable<Donation> sorted = (query.SortBy?.ToLowerInvariant()) switch
        {
            "amount" => desc ? filtered.OrderByDescending(d => d.Amount ?? 0m) : filtered.OrderBy(d => d.Amount ?? 0m),
            "status" => desc ? filtered.OrderByDescending(d => d.Status) : filtered.OrderBy(d => d.Status),
            _ => desc ? filtered.OrderByDescending(d => d.CreatedAtUtc) : filtered.OrderBy(d => d.CreatedAtUtc)
        };

        var list = sorted.ToList();
        var pageItems = list.Skip((p - 1) * ps).Take(ps).Select(d =>
        {
            campaigns.TryGetValue(d.CampaignId, out var c);
            allocSums.TryGetValue(d.Id, out var allocated);
            return MapDonation(d, c, allocated);
        }).ToList();

        return new PagedResult<DonationDto>(pageItems, list.Count, p, ps);
    }

    public async Task<DonationDto> GetDonationByIdAsync(Guid id, CancellationToken ct = default)
    {
        var donation = await _donations.GetByIdAsync(id, ct)
            ?? throw new AppException(404, "Donation not found.");
        var campaign = await _campaigns.GetByIdAsync(donation.CampaignId, ct);
        var allocated = await _donations.GetTotalAllocatedForDonationAsync(donation.Id, ct);
        return MapDonation(donation, campaign, allocated);
    }

    public async Task<DonationDto> CreateDonationAsync(
        Guid actorId,
        CreateDonationRequest req,
        string? idempotencyKey,
        string? ip,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            throw new AppException(400, "Idempotency-Key header is required.");

        var trimmedKey = idempotencyKey.Trim();
        var existing = await _donations.GetByIdempotencyKeyAsync(trimmedKey, ct);
        if (existing != null)
        {
            var existingCampaign = await _campaigns.GetByIdAsync(existing.CampaignId, ct);
            var existingAllocated = await _donations.GetTotalAllocatedForDonationAsync(existing.Id, ct);
            return MapDonation(existing, existingCampaign, existingAllocated);
        }

        var actor = await RoleGuard.EnsureActiveUserAsync(_users, actorId, ct);

        if (req.Type == DonationType.Monetary && (!req.Amount.HasValue || req.Amount.Value <= 0m))
            throw new AppException(422, "Monetary donations require a positive amount.");

        if (req.Type == DonationType.Material && (req.Items == null || req.Items.Count == 0) && (!req.Quantity.HasValue || req.Quantity.Value <= 0m))
            throw new AppException(422, "Material donations require at least one item or a positive quantity.");

        Campaign? campaign;
        if (req.CampaignId.HasValue)
        {
            campaign = await _campaigns.GetByIdAsync(req.CampaignId.Value, ct)
                ?? throw new AppException(404, "Donation campaign not found.");
        }
        else
        {
            campaign = (await _campaigns.ListAsync(ct)).FirstOrDefault(c => c.Status == CampaignStatus.Active)
                ?? throw new AppException(404, "No active fundraising campaign found.");
        }

        if (campaign.Status == CampaignStatus.Cancelled)
            throw new AppException(422, "Cannot donate to a cancelled campaign.");

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            Donor donor;
            if (req.DonorId.HasValue)
            {
                donor = await _donors.GetByIdAsync(req.DonorId.Value, innerCt)
                    ?? throw new AppException(404, "Donor not found.");
            }
            else if (req.IsAnonymous)
            {
                donor = new Donor
                {
                    UserId = null,
                    DisplayName = "Anonymous donor",
                    IsAnonymous = true,
                    CreatedAtUtc = DateTime.UtcNow
                };
                await _donors.AddAsync(donor, innerCt);
            }
            else
            {
                var foundDonor = await _donors.GetByUserIdAsync(actor.Id, innerCt);
                if (foundDonor != null)
                {
                    donor = foundDonor;
                }
                else
                {
                    donor = new Donor
                    {
                        UserId = actor.Id,
                        DisplayName = string.IsNullOrWhiteSpace(req.DonorName) ? actor.FullName : req.DonorName.Trim(),
                        Email = actor.Email,
                        IsAnonymous = false,
                        CreatedAtUtc = DateTime.UtcNow
                    };
                    await _donors.AddAsync(donor, innerCt);
                }
            }

            string? paymentReference = null;
            if (req.Type == DonationType.Monetary)
            {
                var charge = await _paymentGateway.ChargeAsync(
                    new PaymentChargeRequest(donor.Id, campaign.Id, req.Amount!.Value, req.Currency.ToUpperInvariant(), req.PaymentMethodToken, trimmedKey),
                    innerCt);

                if (!charge.Succeeded)
                    throw new AppException(422, charge.FailureReason ?? "Payment authorization failed.");

                paymentReference = charge.PaymentReference;
            }

            var now = DateTime.UtcNow;
            var resolvedQuantity = req.Quantity ?? (req.Items != null && req.Items.Count > 0 ? req.Items.Sum(i => i.Quantity) : null);

            var donation = new Donation
            {
                DonorId = donor.Id,
                CampaignId = campaign.Id,
                DonorName = donor.IsAnonymous ? "Anonymous donor" : (string.IsNullOrWhiteSpace(req.DonorName) ? donor.DisplayName : req.DonorName.Trim()),
                Type = req.Type,
                Amount = req.Type == DonationType.Monetary ? req.Amount : null,
                Currency = req.Currency.ToUpperInvariant(),
                ResourceTypeId = req.ResourceTypeId,
                Quantity = req.Type == DonationType.Material ? resolvedQuantity : null,
                MaterialDescription = req.MaterialDescription?.Trim(),
                PaymentReference = paymentReference,
                Status = DonationStatus.Received,
                IdempotencyKey = trimmedKey,
                ReceivedAtUtc = now,
                CreatedAtUtc = now
            };

            if (req.Items != null)
            {
                foreach (var item in req.Items)
                {
                    donation.Items.Add(new DonationItem
                    {
                        DonationId = donation.Id,
                        Name = item.Name.Trim(),
                        Quantity = item.Quantity,
                        Unit = item.Unit.Trim()
                    });
                }
            }

            var campaignDonations = (await _donations.ListAsync(innerCt))
                .Where(d => d.CampaignId == campaign.Id && d.Type == DonationType.Monetary && d.Amount.HasValue)
                .ToList();
            var avgMonetary = campaignDonations.Count > 0 ? campaignDonations.Average(d => d.Amount!.Value) : 0m;
            var recentCount = await _donations.CountRecentByDonorAsync(donor.Id, now.AddMinutes(-15), innerCt);

            var flagEval = _flaggingStrategy.EvaluateDonation(
                donation,
                campaign.TargetAmount,
                avgMonetary,
                recentCount,
                donor.IsAnonymous);

            donation.IsFlagged = flagEval.IsFlagged;
            donation.FlagReason = flagEval.Reason;

            await _donations.AddAsync(donation, innerCt);

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                donation.IsFlagged ? "DONATION_FLAGGED" : "DONATION_RECEIVED",
                "Donation", donation.Id.ToString(),
                donation.IsFlagged
                    ? $"Donation flagged for human review: {donation.FlagReason}"
                    : $"Received {donation.Type} donation for campaign '{campaign.Name}'.",
                newValue: donation.Type == DonationType.Monetary ? $"{donation.Amount} {donation.Currency}" : $"{donation.Quantity} items",
                ip: ip, ct: innerCt);

            await _events.PublishAsync(
                new DonationReceivedEvent(donation.Id, campaign.Id, donor.Id, donation.Type, donation.Amount, donation.IsFlagged, now),
                innerCt);

            await _uow.SaveChangesAsync(innerCt);

            return MapDonation(donation, campaign, 0m);
        }, ct);
    }

    public async Task<DonationDto> ReviewFlagAsync(Guid actorId, Guid donationId, ReviewDonationFlagRequest req, string? ip, CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.DonorOfficer);

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var donation = await _donations.GetByIdAsync(donationId, innerCt)
                ?? throw new AppException(404, "Donation not found.");

            var prev = $"Flagged={donation.IsFlagged}";
            donation.IsFlagged = req.IsFlagged;
            donation.FlagReason = req.IsFlagged
                ? (string.IsNullOrWhiteSpace(req.Reason) ? donation.FlagReason ?? "Confirmed suspicious by DonorOfficer." : req.Reason.Trim())
                : null;

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                req.IsFlagged ? "DONATION_FLAG_CONFIRMED" : "DONATION_FLAG_CLEARED",
                "Donation", donation.Id.ToString(),
                $"Human review completed. {req.Reason}".Trim(),
                originalValue: prev,
                newValue: $"Flagged={donation.IsFlagged}",
                ip: ip, ct: innerCt);

            await _uow.SaveChangesAsync(innerCt);

            var campaign = await _campaigns.GetByIdAsync(donation.CampaignId, innerCt);
            var allocated = await _donations.GetTotalAllocatedForDonationAsync(donation.Id, innerCt);
            return MapDonation(donation, campaign, allocated);
        }, ct);
    }

    public async Task<PagedResult<DonationAllocationDto>> ListAllocationsAsync(Guid? donationId, Guid? crisisEventId, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps) = PaginationHelper.Normalize(page, pageSize);
        var items = await _donations.ListAllocationsAsync(donationId, crisisEventId, ct);
        var donations = (await _donations.ListAsync(ct)).ToDictionary(d => d.Id);

        var dtos = items.Select(a =>
        {
            donations.TryGetValue(a.DonationId, out var d);
            return new DonationAllocationDto(
                a.Id, a.DonationId, a.CrisisEventId, a.ResourceAllocationId,
                a.Amount, a.Purpose, a.ApprovedByUserId, a.AllocatedAtUtc,
                d?.IsFlagged ?? false, d?.FlagReason);
        }).ToList();

        var pageItems = dtos.Skip((p - 1) * ps).Take(ps).ToList();
        return new PagedResult<DonationAllocationDto>(pageItems, dtos.Count, p, ps);
    }

    public async Task<DonationAllocationDto> AllocateDonationAsync(
        Guid actorId,
        Guid donationId,
        CreateDonationAllocationRequest req,
        string? ip,
        CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.DonorOfficer);

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var donation = await _donations.GetByIdAsync(donationId, innerCt)
                ?? throw new AppException(404, "Donation not found.");

            _ = await _adminRepo.GetCrisisByIdAsync(req.CrisisEventId, innerCt)
                ?? throw new AppException(404, "Crisis event not found.");

            ResourceAllocation? linkedResourceAlloc = null;
            if (req.ResourceAllocationId.HasValue)
            {
                linkedResourceAlloc = await _donations.GetResourceAllocationByIdAsync(req.ResourceAllocationId.Value, innerCt)
                    ?? throw new AppException(404, "Linked resource allocation not found.");
            }

            var alreadyAllocatedForDonation = await _donations.GetTotalAllocatedForDonationAsync(donation.Id, innerCt);
            var campaignRaised = (await _donations.ListAsync(innerCt))
                .Where(d => d.CampaignId == donation.CampaignId && d.Type == DonationType.Monetary && d.Amount.HasValue)
                .Sum(d => d.Amount!.Value);
            var campaignAllocated = await _donations.GetTotalAllocatedForCampaignAsync(donation.CampaignId, innerCt);

            var flagEval = _flaggingStrategy.EvaluateAllocation(
                donation,
                alreadyAllocatedForDonation,
                req.Amount,
                campaignRaised,
                campaignAllocated,
                linkedResourceAlloc);

            if (flagEval.IsFlagged)
            {
                donation.IsFlagged = true;
                donation.FlagReason = string.IsNullOrWhiteSpace(donation.FlagReason)
                    ? flagEval.Reason
                    : $"{donation.FlagReason} | {flagEval.Reason}";
            }

            var now = DateTime.UtcNow;
            var allocation = new DonationAllocation
            {
                DonationId = donation.Id,
                CrisisEventId = req.CrisisEventId,
                ResourceAllocationId = req.ResourceAllocationId,
                Amount = req.Amount,
                Purpose = req.Purpose.Trim(),
                ApprovedByUserId = actor.Id,
                AllocatedAtUtc = now
            };

            await _donations.AddAllocationAsync(allocation, innerCt);

            if (donation.Status == DonationStatus.Received)
                donation.Status = DonationStatus.Allocated;

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                flagEval.IsFlagged ? "DONATION_ALLOCATION_FLAGGED" : "DONATION_ALLOCATED",
                "DonationAllocation", allocation.Id.ToString(),
                flagEval.IsFlagged
                    ? $"Allocation of {allocation.Amount:N2} flagged for human review: {flagEval.Reason}"
                    : $"Allocated {allocation.Amount:N2} from donation {donation.Id} for '{allocation.Purpose}'.",
                newValue: $"{allocation.Amount:N2}",
                ip: ip, ct: innerCt);

            await _events.PublishAsync(
                new DonationAllocatedEvent(allocation.Id, donation.Id, allocation.CrisisEventId, allocation.Amount, donation.IsFlagged, now),
                innerCt);

            await _uow.SaveChangesAsync(innerCt);

            return new DonationAllocationDto(
                allocation.Id, allocation.DonationId, allocation.CrisisEventId,
                allocation.ResourceAllocationId, allocation.Amount, allocation.Purpose,
                allocation.ApprovedByUserId, allocation.AllocatedAtUtc,
                donation.IsFlagged, donation.FlagReason);
        }, ct);
    }

    public async Task<PagedResult<ExpenditureDto>> ListExpendituresAsync(Guid? campaignId, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps) = PaginationHelper.Normalize(page, pageSize);
        var all = await _donations.ListExpendituresAsync(campaignId, ct);
        var dtos = all.Select(e => new ExpenditureDto(e.Id, e.CampaignId, e.Amount, e.Description, e.Category, e.SpentAtUtc, e.RecordedByUserId)).ToList();
        return new PagedResult<ExpenditureDto>(dtos.Skip((p - 1) * ps).Take(ps).ToList(), dtos.Count, p, ps);
    }

    public async Task<ExpenditureDto> RecordExpenditureAsync(Guid actorId, Guid campaignId, CreateExpenditureRequest req, string? ip, CancellationToken ct = default)
    {
        var actor = await RoleGuard.EnsureRoleAsync(_users, actorId, ct, UserRole.DonorOfficer);

        return await _uow.ExecuteInTransactionAsync(async innerCt =>
        {
            var campaign = await _campaigns.GetByIdAsync(campaignId, innerCt)
                ?? throw new AppException(404, "Donation campaign not found.");

            var campaignDonations = (await _donations.ListAsync(innerCt))
                .Where(d => d.CampaignId == campaign.Id)
                .ToList();

            var totalRaised = campaignDonations.Where(d => d.Type == DonationType.Monetary && d.Amount.HasValue).Sum(d => d.Amount!.Value);
            var totalSpentBefore = await _donations.GetTotalSpentForCampaignAsync(campaign.Id, innerCt);

            if (totalRaised > 0m && totalSpentBefore + req.Amount > totalRaised)
                throw new AppException(422, $"Expenditure ({req.Amount:N2}) exceeds remaining campaign funds ({Math.Max(0m, totalRaised - totalSpentBefore):N2}).");

            var now = DateTime.UtcNow;
            var expenditure = new Expenditure
            {
                CampaignId = campaign.Id,
                Amount = req.Amount,
                Description = req.Description.Trim(),
                Category = req.Category.Trim(),
                SpentAtUtc = req.SpentAtUtc ?? now,
                RecordedByUserId = actor.Id
            };

            await _donations.AddExpenditureAsync(expenditure, innerCt);

            // Transition allocated monetary donations to Utilized as cumulative spend covers them
            var cumulativeSpend = totalSpentBefore + req.Amount;
            var running = 0m;
            foreach (var d in campaignDonations.Where(x => x.Type == DonationType.Monetary && x.Amount.HasValue).OrderBy(x => x.CreatedAtUtc))
            {
                running += d.Amount!.Value;
                if (running <= cumulativeSpend && d.Status == DonationStatus.Allocated)
                {
                    d.Status = DonationStatus.Utilized;
                }
            }

            await _audit.RecordAsync(
                actor.Id, actor.FullName, actor.Role.ToString(),
                "EXPENDITURE_RECORDED", "Expenditure", expenditure.Id.ToString(),
                $"Recorded expenditure of {expenditure.Amount:N2} ({expenditure.Category}) for '{campaign.Name}'.",
                newValue: $"{expenditure.Amount:N2}",
                ip: ip, ct: innerCt);

            await _events.PublishAsync(
                new ExpenditureRecordedEvent(expenditure.Id, campaign.Id, expenditure.Amount, expenditure.Category, now),
                innerCt);

            await _uow.SaveChangesAsync(innerCt);

            return new ExpenditureDto(
                expenditure.Id, expenditure.CampaignId, expenditure.Amount,
                expenditure.Description, expenditure.Category, expenditure.SpentAtUtc, expenditure.RecordedByUserId);
        }, ct);
    }

    public async Task<CampaignTransparencyDto> GetCampaignTransparencyAsync(Guid campaignId, CancellationToken ct = default)
    {
        var campaign = await _campaigns.GetByIdAsync(campaignId, ct)
            ?? throw new AppException(404, "Donation campaign not found.");

        var donations = (await _donations.ListAsync(ct))
            .Where(d => d.CampaignId == campaignId)
            .OrderByDescending(d => d.ReceivedAtUtc)
            .ToList();

        var donors = (await _donors.ListAsync(ct)).ToDictionary(d => d.Id);
        var totalAllocated = await _donations.GetTotalAllocatedForCampaignAsync(campaignId, ct);
        var expenditures = await _donations.ListExpendituresAsync(campaignId, ct);

        var monetaryDonations = donations.Where(d => d.Type == DonationType.Monetary && d.Amount.HasValue).ToList();
        var materialCount = donations.Count(d => d.Type == DonationType.Material);
        var totalRaised = monetaryDonations.Sum(d => d.Amount!.Value);
        var totalSpent = expenditures.Sum(e => e.Amount);
        var remaining = Math.Max(0m, totalRaised - totalSpent);
        var utilizationRate = totalRaised > 0m ? Math.Round((totalSpent / totalRaised) * 100m, 2) : 0m;
        var distinctDonors = donations.Select(d => d.DonorId).Distinct().Count();

        var byCategory = expenditures
            .GroupBy(e => e.Category)
            .Select(g => new CategorySpendDto(g.Key, g.Sum(x => x.Amount)))
            .OrderByDescending(x => x.Amount)
            .ToList();

        // Privacy rule: no donor personal data unless not anonymous
        var recentContributions = donations
            .Take(20)
            .Select(d =>
            {
                var isAnon = donors.TryGetValue(d.DonorId, out var donor) && donor.IsAnonymous;
                var displayName = isAnon ? "Anonymous" : d.DonorName;
                return new CampaignTransparencyContributionDto(
                    d.Id, displayName, d.Type, d.Amount, d.Currency, d.ReceivedAtUtc);
            })
            .ToList();

        return new CampaignTransparencyDto(
            campaign.Id,
            campaign.Name,
            campaign.Description,
            campaign.CrisisEventId,
            campaign.Currency,
            campaign.TargetAmount,
            totalRaised,
            totalAllocated,
            totalSpent,
            remaining,
            utilizationRate,
            distinctDonors,
            monetaryDonations.Count,
            materialCount,
            byCategory,
            recentContributions);
    }

    private static DonorDto MapDonor(Donor d) =>
        new(d.Id, d.UserId, d.OrganisationId, d.DisplayName, d.IsAnonymous ? null : d.Email, d.IsAnonymous, d.CreatedAtUtc);

    private static DonationCampaignDto MapCampaign(Campaign c, IReadOnlyList<Donation>? donations)
    {
        var list = donations ?? Array.Empty<Donation>();
        var raised = list.Where(d => d.Type == DonationType.Monetary && d.Amount.HasValue).Sum(d => d.Amount!.Value);
        var donorCount = list.Select(d => d.DonorId).Distinct().Count();
        return new DonationCampaignDto(
            c.Id, c.Name, c.Description, c.TargetAmount, raised, donorCount,
            c.StartsAtUtc, c.EndsAtUtc, c.Status == CampaignStatus.Active, c.Status, c.Currency, c.CrisisEventId);
    }

    private static DonationDto MapDonation(Donation d, Campaign? c, decimal allocatedAmount)
    {
        var items = d.Items.Count > 0
            ? d.Items.Select(i => new DonationItemDto(i.Name, i.Quantity, i.Unit)).ToList()
            : null;

        return new DonationDto(
            d.Id,
            d.DonorId,
            d.DonorName,
            d.Type,
            d.Amount,
            d.Currency,
            items,
            d.CampaignId,
            c?.Name,
            d.Status,
            d.IsFlagged,
            d.FlagReason,
            d.IsFlagged,
            d.FlagReason,
            d.PaymentReference,
            d.CreatedAtUtc,
            c?.CrisisEventId ?? Guid.Empty,
            allocatedAmount);
    }
}
