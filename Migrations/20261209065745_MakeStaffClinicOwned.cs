using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClinicManagementSystem.Migrations
{
    /// <inheritdoc />
    public partial class MakeStaffClinicOwned : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_DoctorAssists_DoctorInfos_DoctorId",
                table: "DoctorAssists");

            migrationBuilder.DropForeignKey(
                name: "FK_DoctorReceptions_DoctorInfos_DoctorId",
                table: "DoctorReceptions");

            migrationBuilder.AlterColumn<int>(
                name: "DoctorId",
                table: "DoctorReceptions",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<int>(
                name: "DoctorId",
                table: "DoctorAssists",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddForeignKey(
                name: "FK_DoctorAssists_DoctorInfos_DoctorId",
                table: "DoctorAssists",
                column: "DoctorId",
                principalTable: "DoctorInfos",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_DoctorReceptions_DoctorInfos_DoctorId",
                table: "DoctorReceptions",
                column: "DoctorId",
                principalTable: "DoctorInfos",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_DoctorAssists_DoctorInfos_DoctorId",
                table: "DoctorAssists");

            migrationBuilder.DropForeignKey(
                name: "FK_DoctorReceptions_DoctorInfos_DoctorId",
                table: "DoctorReceptions");

            migrationBuilder.AlterColumn<int>(
                name: "DoctorId",
                table: "DoctorReceptions",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "DoctorId",
                table: "DoctorAssists",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_DoctorAssists_DoctorInfos_DoctorId",
                table: "DoctorAssists",
                column: "DoctorId",
                principalTable: "DoctorInfos",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_DoctorReceptions_DoctorInfos_DoctorId",
                table: "DoctorReceptions",
                column: "DoctorId",
                principalTable: "DoctorInfos",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
