using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NUnit.Framework;

/// <summary>Team contract: gameplay code uses the project's own stack, queue, linked list, heap and sort.</summary>
public class BannedApiTests
{
    private static readonly Regex Banned = new Regex(
        @"\b(Stack|Queue|LinkedList|PriorityQueue|SortedList|SortedDictionary)<|Array\.Sort|\.Sort\(\)|\.OrderBy|using System\.Linq");

    [Test]
    public void GameplayCode_UsesOwnCollections()
    {
        string here = Here();
        string scripts = Path.Combine(Path.GetDirectoryName(here), "..", "Scripts");
        foreach (string file in Directory.GetFiles(scripts, "*.cs", SearchOption.AllDirectories))
        {
            if (file.Replace('\\', '/').Contains("/Editor/")) continue;
            var match = Banned.Match(File.ReadAllText(file));
            Assert.That(match.Success, Is.False, $"{Path.GetFileName(file)} uses {match.Value}");
        }
    }

    private static string Here([CallerFilePath] string path = "") => path;
}
