using FluentMigrator;

namespace MdExplorer.Migrations.Version202612
{
    /// <summary>Le cartelle preferite della finestra di scelta di file e cartelle: una per riga, per tutti i progetti.</summary>
    [Migration(20261228001, "Create FavoriteFolder for the file picker")]
    public class M2026_12_28_001 : Migration
    {
        public override void Up()
        {
            if (!Schema.Table("FavoriteFolder").Exists())
                Create.Table("FavoriteFolder")
                    .WithColumn("Id").AsGuid().PrimaryKey()
                    .WithColumn("Path").AsString(int.MaxValue).NotNullable()
                    .WithColumn("Name").AsString(500).NotNullable()
                    .WithColumn("SortOrder").AsInt32().NotNullable()
                    .WithColumn("AddedAt").AsDateTime().NotNullable();
        }

        public override void Down()
        {
            if (Schema.Table("FavoriteFolder").Exists()) Delete.Table("FavoriteFolder");
        }
    }
}
