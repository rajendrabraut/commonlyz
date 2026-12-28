using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Commonlyz.Modules.UploadCheck.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "uploadcheck");

            migrationBuilder.CreateTable(
                name: "Video",
                schema: "uploadcheck",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false),
                    PublishedUtc = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Video", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Tick",
                schema: "uploadcheck",
                columns: table => new
                {
                    VideoId = table.Column<int>(type: "int", nullable: false),
                    ItemKey = table.Column<string>(type: "varchar(40)", unicode: false, maxLength: 40, nullable: false),
                    TickedUtc = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tick", x => new { x.VideoId, x.ItemKey });
                    table.ForeignKey(
                        name: "FK_Tick_Video_VideoId",
                        column: x => x.VideoId,
                        principalSchema: "uploadcheck",
                        principalTable: "Video",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Tick",
                schema: "uploadcheck");

            migrationBuilder.DropTable(
                name: "Video",
                schema: "uploadcheck");
        }
    }
}
