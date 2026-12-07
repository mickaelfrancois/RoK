using Rok.Application.Features.Insights;

namespace Rok.ViewModels.Insights;

/// <summary>Turns a listening profile and its badges into localized display models, for Insights and for the yearly recap.</summary>
public static class ListeningProfileTexts
{
    public static ListeningProfileCardViewModel BuildCard(
        ListeningProfile profile,
        double skipRate,
        double replayRate,
        string diversityText,
        IResourceService resourceLoader)
    {
        (string icon, string label, string description) = profile switch
        {
            ListeningProfile.CuriousExplorer => ("🧭", resourceLoader.GetString("Insights_ProfileCuriousExplorer"),
                resourceLoader.GetString("Insights_ProfileCuriousExplorerDescription")),

            ListeningProfile.FaithfulIntense => ("❤️", resourceLoader.GetString("Insights_ProfileFaithfulIntense"),
               resourceLoader.GetString("Insights_ProfileFaithfulIntenseDescription")),

            ListeningProfile.NightOwl => ("🌙", resourceLoader.GetString("Insights_ProfileNightOwl"),
              resourceLoader.GetString("Insights_ProfileNightOwlDescription")),

            ListeningProfile.FocusMode => ("🎯", resourceLoader.GetString("Insights_ProfileFocusMode"),
               resourceLoader.GetString("Insights_ProfileFocusModeDescription")),

            ListeningProfile.ChannelSurfer => ("⚡", resourceLoader.GetString("Insights_ProfileChannelSurfer"),
              resourceLoader.GetString("Insights_ProfileChannelSurferDescription")),

            _ => ("🎵", string.Empty, string.Empty)
        };

        return new ListeningProfileCardViewModel(
            Icon: icon,
            Label: label,
            Description: description,
            SkipRateText: $"{skipRate:F0}%",
            ReplayRateText: $"{replayRate:F0}%",
            DiversityText: diversityText
        );
    }

    public static IReadOnlyList<BadgeViewModel> BuildBadges(IReadOnlyList<BadgeDto> badges, IResourceService resourceLoader)
    {
        return badges.Select(b =>
        {
            (string name, string description) = b.Id switch
            {
                Badge.SmoothListener => (resourceLoader.GetString("Insights_BadgeSmoothListenerName"), resourceLoader.GetString("Insights_BadgeSmoothListenerDescription")),
                Badge.LowSkip => (resourceLoader.GetString("Insights_BadgeLowSkipName"), resourceLoader.GetString("Insights_BadgeLowSkipDescription")),
                Badge.HyperZapper => (resourceLoader.GetString("Insights_BadgeHyperZapperName"), resourceLoader.GetString("Insights_BadgeHyperZapperDescription")),
                Badge.Zapper => (resourceLoader.GetString("Insights_BadgeZapperName"), resourceLoader.GetString("Insights_BadgeZapperDescription")),
                Badge.Obsessed => (resourceLoader.GetString("Insights_BadgeObsessedName"), resourceLoader.GetString("Insights_BadgeObsessedDescription")),
                Badge.ReplayLover => (resourceLoader.GetString("Insights_BadgeReplayLoverName"), resourceLoader.GetString("Insights_BadgeReplayLoverDescription")),
                Badge.FreshSeeker => (resourceLoader.GetString("Insights_BadgeFreshSeekerName"), resourceLoader.GetString("Insights_BadgeFreshSeekerDescription")),
                Badge.Explorer => (resourceLoader.GetString("Insights_BadgeExplorerName"), resourceLoader.GetString("Insights_BadgeExplorerDescription")),
                Badge.Curious => (resourceLoader.GetString("Insights_BadgeCuriousName"), resourceLoader.GetString("Insights_BadgeCuriousDescription")),
                Badge.RestrictedCircle => (resourceLoader.GetString("Insights_BadgeRestrictedCircleName"), resourceLoader.GetString("Insights_BadgeRestrictedCircleDescription")),
                Badge.UltraFocus => (resourceLoader.GetString("Insights_BadgeUltraFocusName"), resourceLoader.GetString("Insights_BadgeUltraFocusDescription")),
                Badge.DeepListener => (resourceLoader.GetString("Insights_BadgeDeepListenerName"), resourceLoader.GetString("Insights_BadgeDeepListenerDescription")),
                Badge.LongPlayer => (resourceLoader.GetString("Insights_BadgeLongPlayerName"), resourceLoader.GetString("Insights_BadgeLongPlayerDescription")),
                Badge.ShortSessions => (resourceLoader.GetString("Insights_BadgeShortSessionsName"), resourceLoader.GetString("Insights_BadgeShortSessionsDescription")),
                Badge.NightOwl => (resourceLoader.GetString("Insights_BadgeNightOwlName"), resourceLoader.GetString("Insights_BadgeNightOwlDescription")),
                Badge.Nocturne => (resourceLoader.GetString("Insights_BadgeNocturneName"), resourceLoader.GetString("Insights_BadgeNocturneDescription")),
                Badge.EarlyBird => (resourceLoader.GetString("Insights_BadgeEarlyBirdName"), resourceLoader.GetString("Insights_BadgeEarlyBirdDescription")),
                Badge.Afterwork => (resourceLoader.GetString("Insights_BadgeAfterworkName"), resourceLoader.GetString("Insights_BadgeAfterworkDescription")),
                Badge.UltraLoyal => (resourceLoader.GetString("Insights_BadgeUltraLoyalName"), resourceLoader.GetString("Insights_BadgeUltraLoyalDescription")),
                Badge.Loyal => (resourceLoader.GetString("Insights_BadgeLoyalName"), resourceLoader.GetString("Insights_BadgeLoyalDescription")),
                Badge.Eclectic => (resourceLoader.GetString("Insights_BadgeEclecticName"), resourceLoader.GetString("Insights_BadgeEclecticDescription")),
                _ => (string.Empty, string.Empty)
            };

            return new BadgeViewModel(b.Icon, name, description);
        }).ToList();
    }
}