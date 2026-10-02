using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PlaylistFetcher.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UniquePlaylistSource : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Playlists_SourceId",
                table: "Playlists",
                column: "SourceId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Playlists_SourceId",
                table: "Playlists");
        }
    }
}
