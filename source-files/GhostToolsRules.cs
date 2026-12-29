namespace OrbitMenu;

internal static class GhostToolsRules
{
    internal static bool Ability(bool enabled,bool session,bool started,bool owned,bool current,bool dead,bool assigned,bool intro,bool meeting)
        =>enabled&&session&&started&&owned&&current&&dead&&assigned&&!intro&&!meeting;
    internal static bool Hide(bool enabled,bool viewerDead,bool remote,bool targetDead)
        =>enabled&&viewerDead&&remote&&targetDead;
    internal static bool Visible(bool reveal,bool hide,bool viewerDead,bool remote,bool targetDead)
        =>targetDead&&remote&&!Hide(hide,viewerDead,remote,targetDead)&&(viewerDead||reveal);
}
