namespace Delta.Workspace;

public static class WorkspaceToast
{
    public static event Action<string,bool>? Requested;
    public static void Show(string message,bool isError=false)=>Requested?.Invoke(message,isError);
}
