using FluentNHibernate.Mapping;
using MdExplorer.Abstractions.Entities.UserDB;

namespace MDExplorer.DataAccess.Mapping
{
    public class AgentLaunchMap : ClassMap<AgentLaunch>
    {
        public AgentLaunchMap()
        {
            Table("AgentLaunch");
            Id(x => x.Id).GeneratedBy.GuidComb();
            Map(x => x.RunId).Length(64).Not.Nullable();
            Map(x => x.ProjectPath).Length(int.MaxValue).Not.Nullable();
            Map(x => x.AgentName).Length(500).Not.Nullable();
            Map(x => x.AgentFilePath).Length(int.MaxValue).Not.Nullable();
            Map(x => x.Prompt).Length(int.MaxValue).Not.Nullable();
            Map(x => x.ParameterValuesJson).Length(int.MaxValue).Nullable();
            Map(x => x.CopyPrompt).Length(int.MaxValue).Nullable();
            Map(x => x.Engine).Length(100).Nullable();
            Map(x => x.Model).Length(200).Nullable();
            Map(x => x.StartedAt).Not.Nullable();
        }
    }
}
