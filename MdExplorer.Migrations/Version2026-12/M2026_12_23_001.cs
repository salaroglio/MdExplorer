using FluentMigrator;

namespace MdExplorer.Migrations.Version202612
{
    /// <summary>
    /// Consegne condivise (sprint 2026-12-23): chi ha lanciato l'agente, se non è successo su questo computer, e chi ha deciso.
    /// NULL in LaunchedBy = la consegna è nata qui.
    /// </summary>
    [Migration(20261223001, "Add AgentMergeRequest.LaunchedBy and DecidedBy")]
    public class M2026_12_23_001 : Migration
    {
        public override void Up()
        {
            if (!Schema.Table("AgentMergeRequest").Exists()) return;
            if (!Schema.Table("AgentMergeRequest").Column("LaunchedBy").Exists())
                Alter.Table("AgentMergeRequest").AddColumn("LaunchedBy").AsString(320).Nullable();
            if (!Schema.Table("AgentMergeRequest").Column("DecidedBy").Exists())
                Alter.Table("AgentMergeRequest").AddColumn("DecidedBy").AsString(320).Nullable();
        }

        public override void Down()
        {
            // SQLite non toglie colonne: smettere di mapparle è ciò che le ritira.
        }
    }
}
