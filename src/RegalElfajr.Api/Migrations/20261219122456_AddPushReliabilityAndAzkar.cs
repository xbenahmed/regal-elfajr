using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RegalElfajr.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddPushReliabilityAndAzkar : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "AzkarAmLoggedOn",
                table: "PushSubscriptions",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "AzkarAmMinutes",
                table: "PushSubscriptions",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "AzkarPmLoggedOn",
                table: "PushSubscriptions",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "AzkarPmMinutes",
                table: "PushSubscriptions",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeviceHint",
                table: "PushSubscriptions",
                type: "nvarchar(48)",
                maxLength: 48,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastSendAt",
                table: "PushSubscriptions",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastSendStatus",
                table: "PushSubscriptions",
                type: "varchar(32)",
                unicode: false,
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Paused",
                table: "PushSubscriptions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ScheduledTestAt",
                table: "PushSubscriptions",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Error",
                table: "PushSendLogs",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "PushSendLogs",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AzkarAmLoggedOn",
                table: "PushSubscriptions");

            migrationBuilder.DropColumn(
                name: "AzkarAmMinutes",
                table: "PushSubscriptions");

            migrationBuilder.DropColumn(
                name: "AzkarPmLoggedOn",
                table: "PushSubscriptions");

            migrationBuilder.DropColumn(
                name: "AzkarPmMinutes",
                table: "PushSubscriptions");

            migrationBuilder.DropColumn(
                name: "DeviceHint",
                table: "PushSubscriptions");

            migrationBuilder.DropColumn(
                name: "LastSendAt",
                table: "PushSubscriptions");

            migrationBuilder.DropColumn(
                name: "LastSendStatus",
                table: "PushSubscriptions");

            migrationBuilder.DropColumn(
                name: "Paused",
                table: "PushSubscriptions");

            migrationBuilder.DropColumn(
                name: "ScheduledTestAt",
                table: "PushSubscriptions");

            migrationBuilder.DropColumn(
                name: "Error",
                table: "PushSendLogs");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "PushSendLogs");
        }
    }
}
