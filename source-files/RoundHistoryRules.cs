namespace OrbitMenu;
internal sealed class RoundHistoryRules
{
    private bool started;
    internal int Number { get; private set; }
    internal void Observe(bool playing){if(playing&&!started)Number++;started=playing;}
}
