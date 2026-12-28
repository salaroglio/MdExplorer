using FluentNHibernate.Mapping;
using MdExplorer.Abstractions.Entities.UserDB;

namespace MDExplorer.DataAccess.Mapping
{
    public class FavoriteFolderMap : ClassMap<FavoriteFolder>
    {
        public FavoriteFolderMap()
        {
            Table("FavoriteFolder");
            Id(x => x.Id).GeneratedBy.GuidComb();
            Map(x => x.Path).Length(int.MaxValue).Not.Nullable();
            Map(x => x.Name).Length(500).Not.Nullable();
            Map(x => x.SortOrder).Not.Nullable();
            Map(x => x.AddedAt).Not.Nullable();
        }
    }
}
