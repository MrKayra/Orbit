namespace OrbitMenu;
internal static class MeetingControlInputRules
{
    internal static bool DeadHostInput(bool dead,bool host,bool canChoose,bool visible,bool menu,bool chat)
        =>dead&&host&&canChoose&&visible&&!menu&&!chat;
}
