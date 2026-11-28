using System.IO;
using System.Text;
using Microsoft.Build.Framework;
using MsBuildTask = Microsoft.Build.Utilities.Task;

namespace NativeUI.Build;

/// <summary>
/// Bundles one or more CSS input files into a single <c>nativeui.css</c> output file.
/// </summary>
public sealed class BundleCss : MsBuildTask
{
    /// <summary>
    /// Gets or sets the ordered CSS input files to bundle.
    /// </summary>
    [Required]
    public ITaskItem[] Files { get; set; } = [];

    /// <summary>
    /// Gets or sets the destination CSS file path.
    /// </summary>
    [Required]
    public string OutputFile { get; set; } = string.Empty;

    /// <inheritdoc />
    public override bool Execute()
    {
        StringBuilder combined = new();
        foreach (ITaskItem item in Files)
        {
            string path = item.ItemSpec;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                continue;
            }

            string text = File.ReadAllText(path, Encoding.UTF8);
            if (string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            if (combined.Length > 0)
            {
                combined.AppendLine();
            }

            combined.Append(text);
        }

        string? dir = Path.GetDirectoryName(OutputFile);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.WriteAllText(OutputFile, combined.ToString(), Encoding.UTF8);
        return true;
    }
}
