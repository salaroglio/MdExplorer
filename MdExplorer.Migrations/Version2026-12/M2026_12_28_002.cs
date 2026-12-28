using FluentMigrator;

namespace MdExplorer.Migrations.Version202612
{
    /// <summary>Con che cosa è partito ogni lancio a mano o pianificato, per rieseguirlo nella copia dell'agente.</summary>
    [Migration(20261228002, "Create AgentLaunch to run a manual launch again in the agent's copy")]
    public class M2026_12_28_002 : Migration
    {
        public override void Up()
        {
            if (Schema.Table("AgentLaunch").Exists()) return;
            Create.Table("AgentLaunch")
                .WithColumn("Id").AsGuid().PrimaryKey()
                .WithColumn("RunId").AsString(64).NotNullable().Indexed("IX_AgentLaunch_RunId")
                .WithColumn("ProjectPath").AsString(int.MaxValue).NotNullable()
                .WithColumn("AgentName").AsString(500).NotNullable()
                .WithColumn("AgentFilePath").AsString(int.MaxValue).NotNullable()
                .WithColumn("Prompt").AsString(int.MaxValue).NotNullable()
                .WithColumn("ParameterValuesJson").AsString(int.MaxValue).Nullable()
                .WithColumn("CopyPrompt").AsString(int.MaxValue).Nullable()
                .WithColumn("Engine").AsString(100).Nullable()
                .WithColumn("Model").AsString(200).Nullable()
                .WithColumn("StartedAt").AsDateTime().NotNullable();
        }

        public override void Down()
        {
            if (Schema.Table("AgentLaunch").Exists()) Delete.Table("AgentLaunch");
        }
    }
}
