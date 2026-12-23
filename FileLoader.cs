using System.Reflection;
using System.Runtime.CompilerServices;

namespace SubTools;
public static class FileLoader
{
    //Ensure all classes of type SubFile are register at startup!
    static FileLoader()
    {
        foreach (var type in Assembly.GetExecutingAssembly().GetTypes())
        {
            if (!type.IsAbstract && typeof(SubFile).IsAssignableFrom(type))
                RuntimeHelpers.RunClassConstructor(type.TypeHandle);
        }
    }
    private readonly static List<string> InputExtensions = [];
    private readonly static List<Type> InputTypes = [];
    public static void AddType( Type type, string extension )
    {
        InputTypes.Add(type);
        InputExtensions.Add(extension);
    }
    public static SubFile? CreateSubFile( string extension )
    {
        var Index = InputExtensions.IndexOf( extension );
        if( Index == -1)
        {
            return null;
        }
        else
        {
            return (SubFile?)Activator.CreateInstance(InputTypes[Index]);
        }
        /*switch( extension)
        {
            case ".srt" :
                return new SubFileSRT();
            case ".vtt" :
                return new SubFileVTT();
            case ".ssa" :
                return new SubFileSSA();
            case ".ass" :
                return new SubFileASS();
            default : return null;
        }*/
    }
    internal static readonly List<SubFile> SubFiles = [];
    public static bool Load( string filePath )
    {
        string extension = Path.GetExtension(filePath).ToLower();
        SubFile? subFile = CreateSubFile( extension );
        if( subFile == null ){
            ConsoleHelper.Warning($"File type {extension} not supported");
            return false;
        }

        subFile.Load( filePath );
        if ( subFile.DialoguesCount == 0 )
        {
            ConsoleHelper.Warning($"No valid entries in {filePath}");
            return false;
        }
        else
        {
            SubFiles.Add( subFile );
            return true;
        }
    }

    public static void Load( string[]? inputPaths )
    {
        //remove old
        SubFiles.Clear();

        //clear prepared tables
        Restyler.PrepareSSADialogueStyles();
        Restyler.PrepareGroupsListExtras();

        var matchedFiles = new List<string>();
        if (inputPaths is null || inputPaths.Length == 0)
        {
            inputPaths = InputExtensions.Select(extension => "*" + extension).ToArray();
        }
        foreach( string inputPath in inputPaths )
        {
            if ( Directory.Exists(inputPath) )
            {
                //add all directory files, TopDirectoryOnly
                var directory = Path.GetFullPath(inputPath);//get full directory name
                matchedFiles.AddRange( Directory.GetFiles( directory, "*", SearchOption.TopDirectoryOnly) );
            }
            else
            {
                //add file or files( with pattern )
                var directory = Path.GetDirectoryName(inputPath);//extract Directory
                directory = string.IsNullOrEmpty(directory)? Directory.GetCurrentDirectory() : directory; //use CurrentDirectory as the default if directory is empty
                directory = Path.GetFullPath(directory);//get full directory name
                var pattern = Path.GetFileName(inputPath)??inputPath;
                matchedFiles.AddRange( Directory.GetFiles( directory, pattern ) );
            }
        }
        
        if ( matchedFiles.Count == 0 ) //throw new InvalidOperationException("No input files found for the provided pattern.");
            ConsoleHelper.Warning("No input files found for the provided pattern.");

        var totalFiles = 0;
        foreach ( string inputFilePath in matchedFiles )
        {
            try
            {
                //load
                ConsoleHelper.Verbose($"{inputFilePath}", "Loading: ");
                if ( Load( inputFilePath ) )
                    totalFiles++;
            }
            catch (Exception err)
            {
                ConsoleHelper.Error(err.Message);
            }
        }
        ConsoleHelper.Success($"Files Loaded: {totalFiles}", "Completed. ");
    }

}
