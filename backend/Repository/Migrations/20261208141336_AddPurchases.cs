using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Repository.Migrations
{
    /// <inheritdoc />
    public partial class AddPurchases : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PurchasesInvoices",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    InvoiceNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    BusinessPartnerId = table.Column<int>(type: "INTEGER", nullable: false),
                    BusinessPartnerName = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    BusinessPartnerPhone = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    BusinessPartnerAddress = table.Column<string>(type: "TEXT", maxLength: 250, nullable: false),
                    BusinessPartnerRegistrationNumber = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    TransactionId = table.Column<int>(type: "INTEGER", nullable: false),
                    IsDraft = table.Column<bool>(type: "INTEGER", nullable: false),
                    PaymentState = table.Column<int>(type: "INTEGER", nullable: false),
                    Reference = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    ExpectedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ReceivedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    DueDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    TotalAmount = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    PaidAmount = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchasesInvoices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PurchasesInvoices_Suppliers_BusinessPartnerId",
                        column: x => x.BusinessPartnerId,
                        principalTable: "Suppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BatchDetails",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    InvoiceId = table.Column<int>(type: "INTEGER", nullable: false),
                    ProductId = table.Column<int>(type: "INTEGER", nullable: false),
                    ProductName = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    ProductBarCode = table.Column<string>(type: "TEXT", maxLength: 14, nullable: true),
                    ProductRetailSellPrice = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    ProductPurchasePrice = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    ProductQuantity = table.Column<decimal>(type: "TEXT", precision: 18, scale: 3, nullable: false),
                    ProductStockLevel = table.Column<decimal>(type: "TEXT", precision: 18, scale: 3, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BatchDetails", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BatchDetails_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BatchDetails_PurchasesInvoices_InvoiceId",
                        column: x => x.InvoiceId,
                        principalTable: "PurchasesInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BatchDetails_InvoiceId",
                table: "BatchDetails",
                column: "InvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_BatchDetails_ProductId",
                table: "BatchDetails",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchasesInvoices_BusinessPartnerId",
                table: "PurchasesInvoices",
                column: "BusinessPartnerId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchasesInvoices_InvoiceNumber",
                table: "PurchasesInvoices",
                column: "InvoiceNumber",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BatchDetails");

            migrationBuilder.DropTable(
                name: "PurchasesInvoices");
        }
    }
}
