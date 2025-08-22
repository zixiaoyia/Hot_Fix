using System.IO;
using UnityEditor;

public class CreateAndRenameLuaScript
{
    private static readonly string FILE_NAME = "NewLuaScript.lua";
    private static readonly string DEFAULT_CONTENT = "print(\"Hello, World!\")\n";

    [MenuItem("Assets/Create/Lua Script", false, 80)]
    public static void CreateNewLuaScript()
    {
        string path = AssetDatabase.GetAssetPath(Selection.activeObject);
        if (path == "")
        {
            path = "Assets";
        }
        else if (!AssetDatabase.IsValidFolder(path))
        {
            path = Path.GetDirectoryName(path);
        }
        path = Path.Combine(path, FILE_NAME);
        string newFilePath = AssetDatabase.GenerateUniqueAssetPath(path);
        ProjectWindowUtil.CreateAssetWithContent(newFilePath, DEFAULT_CONTENT);
    }
}
