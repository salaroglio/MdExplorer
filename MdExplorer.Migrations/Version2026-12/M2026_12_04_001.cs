using FluentMigrator;

namespace MdExplorer.Migrations.Version202612
{
    /// <summary>
    /// Il ramo di destinazione di una consegna (sprint 2026-12-04-Ramo-Del-Workflow, F0): dove entra il lavoro quando lo si
    /// autorizza, cioè il ramo del giro o quello da cui il lavoro è partito. Prima si fondeva sempre nel ramo predefinito del
    /// repository. NULL = una richiesta nata prima: il suo lavoro partiva dal ramo predefinito, e lì entra.
    /// </summary>
    [Migration(20261204001, "Add AgentMergeRequest.BaseBranch")]
    public class M2026_12_04_001 : Migration
    {
        public override void Up()
        {
            if (Schema.Table("AgentMergeRequest").Exists()
                && !Schema.Table("AgentMergeRequest").Column("BaseBranch").Exists())
                Alter.Table("AgentMergeRequest").AddColumn("BaseBranch").AsString(500).Nullable();
        }

        public override void Down()
        {
            // SQLite non toglie colonne: smettere di mapparle è ciò che le ritira.
        }
    }
}
