using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PlaylistFetcher.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DownloadPipeline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FilePath",
                table: "Tracks",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MatchId",
                table: "Tracks",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MatchQuality",
                table: "Tracks",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "MatchScore",
                table: "Tracks",
                type: "REAL",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MatchSource",
                table: "Tracks",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MatchTitle",
                table: "Tracks",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsPaused",
                table: "Playlists",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FilePath",
                table: "Tracks");

            migrationBuilder.DropColumn(
                name: "MatchId",
                table: "Tracks");

            migrationBuilder.DropColumn(
                name: "MatchQuality",
                table: "Tracks");

            migrationBuilder.DropColumn(
                name: "MatchScore",
                table: "Tracks");

            migrationBuilder.DropColumn(
                name: "MatchSource",
                table: "Tracks");

            migrationBuilder.DropColumn(
                name: "MatchTitle",
                table: "Tracks");

            migrationBuilder.DropColumn(
                name: "IsPaused",
                table: "Playlists");
        }
    }
}
