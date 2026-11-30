using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KodaStore.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261130093956_UpdateOrderIdempotency : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "RequestHash",
            schema: "dbo",
            table: "OrderIdempotencyRequests",
            type: "varchar(64)",
            unicode: false,
            maxLength: 64,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(64)",
            oldMaxLength: 64);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "RequestHash",
            schema: "dbo",
            table: "OrderIdempotencyRequests",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "varchar(64)",
            oldUnicode: false,
            oldMaxLength: 64);
    }
}
