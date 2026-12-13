using MdExplorer.Features.Yaml.Interfaces;
using MdExplorer.Features.Yaml.Models;
using Remotion.Linq.Clauses.ResultOperators;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.IO;
using YamlDotNet.RepresentationModel;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace MdExplorer.Features.Yaml
{
    public class YamlDocumentDescriptorParser : IYamlParser<MdExplorerDocumentDescriptor>
    {
        public YamlDocumentDescriptorParser()
        {

        }

        public MatchCollection GetMatches(string markdown)
        {
            Regex rx = new Regex(@"^-{3}(.*?)-{3}", // missing 
                               RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Singleline);
            var matches = rx.Matches(markdown);
            return matches;
        }

        public MdExplorerDocumentDescriptor GetDescriptor(string markdown)
        {
            try
            {
                var matches = GetMatches(markdown);
                var yml = matches.Count() > 0 ? matches[0].Groups[1].Value : null;
                if (yml == null)
                    return null;

                // Un documento con le chiavi di MDE sotto mde: (la forma compatibile con OKF): si legge come quello di oggi.
                var front = MdeFrontMatter.Read(markdown);
                if (WritesUnderMde(front))
                    yml = EffectiveYaml(front);

                // The front matter also holds keys the descriptor does not model (the slides'
                // reveal: block): they must not hide the ones it does.
                var deserializer = new DeserializerBuilder()
                                .WithNamingConvention(UnderscoredNamingConvention.Instance)  // see height_in_inches in sample yml 
                                .IgnoreUnmatchedProperties()
                                .Build();
                var yamlDescriptor = deserializer.Deserialize<MdExplorerDocumentDescriptor>(yml);
                return yamlDescriptor;
            }
            catch (Exception ex)
            {
                var message = ex.Message;
                return null;
            }
        }

        public string SetDescriptor(MdExplorerDocumentDescriptor descriptor, string markdown) {
            var matches = GetMatches(markdown);
            var yamlOld = matches.Count() > 0 ? matches[0].Groups[1].Value : null;

            var serialized = SerializeDescriptor(descriptor);
            // La forma del documento si conserva: chi ha le chiavi di MDE sotto mde: le ritrova lì.
            var yamlNew = WritesUnderMde(MdeFrontMatter.Read(markdown))
                ? string.Concat("---", System.Environment.NewLine, UnderMde(serialized, yamlOld), "---")
                : string.Concat("---", System.Environment.NewLine, serialized,
                    UnknownKeysAsWritten(yamlOld, TopLevelKeys(serialized)), "---");

            markdown = markdown.Replace(matches[0].Groups[0].Value, yamlNew);
            return markdown;
        }

        /// <summary>
        /// The text of the top-level keys of <paramref name="yaml"/> that the descriptor does not
        /// write, exactly as the user wrote them (comments and quoting included): a key's text runs
        /// from its line to the line of the next top-level key.
        /// </summary>
        private static string UnknownKeysAsWritten(string yaml, ISet<string> knownKeys)
        {
            var root = RootMapping(yaml);
            if (root == null)
                return string.Empty;

            var lines = yaml.Split('\n');
            // Mark.Line counts from 1.
            var keys = root.Children.Keys.OfType<YamlScalarNode>()
                .Select(k => (Name: k.Value, Line: (int)k.Start.Line - 1))
                .OrderBy(k => k.Line)
                .ToList();

            var kept = new StringBuilder();
            for (var i = 0; i < keys.Count; i++)
            {
                if (knownKeys.Contains(keys[i].Name))
                    continue;
                var end = i + 1 < keys.Count ? keys[i + 1].Line : lines.Length;
                var text = string.Join("\n", lines.Skip(keys[i].Line).Take(end - keys[i].Line)).TrimEnd();
                kept.Append(text).Append('\n');
            }
            return kept.ToString();
        }

        /// <summary>Le chiavi del descrittore che restano al primo livello anche nella forma nuova: in OKF hanno lo stesso significato.</summary>
        private static readonly string[] SharedKeys = { "title" };

        private static bool WritesUnderMde(MdeFrontMatter front)
            => front.Form is MdeFrontMatterForm.Namespaced or MdeFrontMatterForm.Mixed;

        /// <summary>Le chiavi del descrittore come se fossero tutte al primo livello: quelle di MDE prese dove <see cref="MdeFrontMatter"/> le legge.</summary>
        private static string EffectiveYaml(MdeFrontMatter front)
        {
            var effective = new YamlMappingNode();
            foreach (var key in SharedKeys)
                if (front.Top(key) is { } shared) effective.Add(key, shared);
            foreach (var key in MdeFrontMatter.MdeKeys)
                if (front.MdeNode(key) is { } node) effective.Add(key, node);
            using var writer = new StringWriter();
            new YamlStream(new YamlDocument(effective)).Save(writer, false);
            return writer.ToString();
        }

        /// <summary>
        /// Il blocco nuovo di un documento che tiene le chiavi di MDE sotto <c>mde:</c>: <c>title</c> e le chiavi che il
        /// descrittore non scrive restano al primo livello come sono scritte, le chiavi del descrittore vanno sotto
        /// <c>mde:</c> insieme a quelle che c'erano già (una chiave del descrittore rimasta al primo livello sparisce da lì).
        /// </summary>
        private static string UnderMde(string serialized, string yamlOld)
        {
            var nl = System.Environment.NewLine;
            var newLines = serialized.Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
            var written = Segments(newLines, RootMapping(serialized), newLines.Length);
            var known = new HashSet<string>(written.Select(s => s.Name));

            var oldLines = (yamlOld ?? string.Empty).Replace("\r\n", "\n").Split('\n');
            var oldRoot = RootMapping(yamlOld);
            var top = Segments(oldLines, oldRoot, oldLines.Length);
            var mde = oldRoot != null && oldRoot.Children.TryGetValue(new YamlScalarNode(MdeFrontMatter.Namespace), out var node) ? node as YamlMappingNode : null;
            if (mde != null && mde.Style == YamlDotNet.Core.Events.MappingStyle.Flow)
                throw new InvalidOperationException(MdExplorer.Features.Services.UiText.Say(
                    "Il ramo 'mde:' dei metadati è scritto su una riga sola fra parentesi graffe: riscrivilo con una chiave per riga e riprova.",
                    "The 'mde:' branch of the front matter is written on one line between braces: rewrite it with one key per line and try again."));

            var mdeSegment = top.FirstOrDefault(s => s.Name == MdeFrontMatter.Namespace);
            var under = mde != null ? Segments(oldLines, mde, mdeSegment.End) : new List<(string Name, int Start, int End)>();
            var indent = new string(' ', mde != null && mde.Children.Count > 0 ? (int)mde.Children.Keys.First().Start.Column - 1 : 2);

            var result = new StringBuilder();
            void Keep(string[] lines, (string Name, int Start, int End) s)
                => result.Append(string.Join("\n", lines.Skip(s.Start).Take(s.End - s.Start)).TrimEnd()).Append(nl);

            foreach (var s in written.Where(s => SharedKeys.Contains(s.Name))) Keep(newLines, s);
            foreach (var s in top.Where(s => !known.Contains(s.Name) && s.Name != MdeFrontMatter.Namespace)) Keep(oldLines, s);
            result.Append(MdeFrontMatter.Namespace).Append(':').Append(nl);
            foreach (var s in written.Where(s => !SharedKeys.Contains(s.Name)))
                foreach (var line in newLines.Skip(s.Start).Take(s.End - s.Start))
                    result.Append(line.Length == 0 ? line : indent + line).Append(nl);
            foreach (var s in under.Where(s => !known.Contains(s.Name) || SharedKeys.Contains(s.Name))) Keep(oldLines, s);
            return result.ToString();
        }

        /// <summary>Le chiavi di una mappa con le righe (da 0, fine esclusa) che ciascuna occupa nel testo: una chiave arriva fino alla successiva.</summary>
        private static List<(string Name, int Start, int End)> Segments(string[] lines, YamlMappingNode mapping, int end)
        {
            var result = new List<(string Name, int Start, int End)>();
            if (mapping == null) return result;
            // Mark.Line conta da 1.
            var keys = mapping.Children.Keys.OfType<YamlScalarNode>().Select(k => (Name: k.Value, Line: (int)k.Start.Line - 1)).OrderBy(k => k.Line).ToList();
            for (var i = 0; i < keys.Count; i++)
                result.Add((keys[i].Name, keys[i].Line, i + 1 < keys.Count ? keys[i + 1].Line : Math.Min(end, lines.Length)));
            return result;
        }

        private static ISet<string> TopLevelKeys(string yaml)
            => new HashSet<string>(RootMapping(yaml)?.Children.Keys.OfType<YamlScalarNode>().Select(k => k.Value)
                                   ?? Enumerable.Empty<string>());

        private static YamlMappingNode RootMapping(string yaml)
        {
            if (string.IsNullOrWhiteSpace(yaml))
                return null;
            var stream = new YamlStream();
            stream.Load(new StringReader(yaml));
            return stream.Documents.Count > 0 ? stream.Documents[0].RootNode as YamlMappingNode : null;
        }



        public string SerializeDescriptor(MdExplorerDocumentDescriptor descriptor)
        {
            var serializer = new SerializerBuilder()
                            .WithNamingConvention(UnderscoredNamingConvention.Instance)  // see height_in_inches in sample yml 
                            .Build();
            var toReturn = serializer.Serialize(descriptor);
            return toReturn;
        }
    }


}
