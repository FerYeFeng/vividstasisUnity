namespace VividUnity
{
    public static class BetweenspaceGameplay
    {
        public static void Complete(GmlRuntime runtime, PlaySession session, string difficulty)
        {
            if (!GmlRuntime.Truth(GmlRuntime.Member(runtime.global,"in_betweenspace"))) return;
            int index=System.Array.IndexOf(new[]{"OPENING","MIDDLE","FINALE"},difficulty);
            if(index<0) return;
            runtime.global["songselect_difficulty"]=(double)index;
            runtime.Invoke("unity_betweenspace_results",
                new GmlObject {{"acc_score",(double)session.Score}});
        }
    }
}
