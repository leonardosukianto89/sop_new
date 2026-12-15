using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class BankPartnerAccount20260727 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Banks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ReferenceCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    BankCode = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ShortName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    BankType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    CountryCode = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    SwiftBic = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    Website = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    LogoAttachmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    MergedIntoBankId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    InternalNote = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    CustomData = table.Column<string>(type: "text", nullable: false, defaultValue: "{}"),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Banks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Banks_Attachments_LogoAttachmentId",
                        column: x => x.LogoAttachmentId,
                        principalTable: "Attachments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Banks_Banks_MergedIntoBankId",
                        column: x => x.MergedIntoBankId,
                        principalTable: "Banks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Banks_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Banks_Users_DeletedBy",
                        column: x => x.DeletedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Banks_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PartnerBankAccounts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessPartnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ReferenceCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    BankId = table.Column<Guid>(type: "uuid", nullable: false),
                    BankBranchName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    AccountNumberEncrypted = table.Column<byte[]>(type: "bytea", maxLength: 256, nullable: false),
                    EncryptionKeyReference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    AccountNumberHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    AccountNumberLast4 = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    AccountHolderName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CurrencyId = table.Column<Guid>(type: "uuid", nullable: false),
                    SwiftBic = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    Purpose = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    VerificationStatus = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    VerifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    VerifiedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    InternalNote = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    CustomData = table.Column<string>(type: "text", nullable: false, defaultValue: "{}"),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PartnerBankAccounts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PartnerBankAccounts_Banks_BankId",
                        column: x => x.BankId,
                        principalTable: "Banks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PartnerBankAccounts_BusinessPartners_BusinessPartnerId",
                        column: x => x.BusinessPartnerId,
                        principalTable: "BusinessPartners",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PartnerBankAccounts_Currencies_CurrencyId",
                        column: x => x.CurrencyId,
                        principalTable: "Currencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PartnerBankAccounts_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PartnerBankAccounts_Users_DeletedBy",
                        column: x => x.DeletedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PartnerBankAccounts_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PartnerBankAccounts_Users_VerifiedBy",
                        column: x => x.VerifiedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PartnerBankAccountPrimaries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessPartnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    CurrencyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Direction = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    PartnerBankAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PartnerBankAccountPrimaries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PartnerBankAccountPrimaries_BusinessPartners_BusinessPartne~",
                        column: x => x.BusinessPartnerId,
                        principalTable: "BusinessPartners",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PartnerBankAccountPrimaries_Currencies_CurrencyId",
                        column: x => x.CurrencyId,
                        principalTable: "Currencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PartnerBankAccountPrimaries_PartnerBankAccounts_PartnerBank~",
                        column: x => x.PartnerBankAccountId,
                        principalTable: "PartnerBankAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PartnerBankAccountPrimaries_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PartnerBankAccountPrimaries_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Banks_Code",
                table: "Banks",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Banks_CountryCode_BankCode",
                table: "Banks",
                columns: new[] { "CountryCode", "BankCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Banks_CreatedBy",
                table: "Banks",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_Banks_DeletedBy",
                table: "Banks",
                column: "DeletedBy");

            migrationBuilder.CreateIndex(
                name: "IX_Banks_IsDeleted",
                table: "Banks",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_Banks_LogoAttachmentId",
                table: "Banks",
                column: "LogoAttachmentId");

            migrationBuilder.CreateIndex(
                name: "IX_Banks_MergedIntoBankId",
                table: "Banks",
                column: "MergedIntoBankId");

            migrationBuilder.CreateIndex(
                name: "IX_Banks_ReferenceCode",
                table: "Banks",
                column: "ReferenceCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Banks_UpdatedBy",
                table: "Banks",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PartnerBankAccountPrimaries_BusinessPartnerId_CurrencyId_Di~",
                table: "PartnerBankAccountPrimaries",
                columns: new[] { "BusinessPartnerId", "CurrencyId", "Direction" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PartnerBankAccountPrimaries_CreatedBy",
                table: "PartnerBankAccountPrimaries",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PartnerBankAccountPrimaries_CurrencyId",
                table: "PartnerBankAccountPrimaries",
                column: "CurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_PartnerBankAccountPrimaries_PartnerBankAccountId",
                table: "PartnerBankAccountPrimaries",
                column: "PartnerBankAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_PartnerBankAccountPrimaries_UpdatedBy",
                table: "PartnerBankAccountPrimaries",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PartnerBankAccounts_AccountNumberHash",
                table: "PartnerBankAccounts",
                column: "AccountNumberHash");

            migrationBuilder.CreateIndex(
                name: "IX_PartnerBankAccounts_BankId",
                table: "PartnerBankAccounts",
                column: "BankId");

            migrationBuilder.CreateIndex(
                name: "IX_PartnerBankAccounts_BusinessPartnerId_IsActive_IsDeleted",
                table: "PartnerBankAccounts",
                columns: new[] { "BusinessPartnerId", "IsActive", "IsDeleted" });

            migrationBuilder.CreateIndex(
                name: "IX_PartnerBankAccounts_Code",
                table: "PartnerBankAccounts",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PartnerBankAccounts_CreatedBy",
                table: "PartnerBankAccounts",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PartnerBankAccounts_CurrencyId",
                table: "PartnerBankAccounts",
                column: "CurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_PartnerBankAccounts_DeletedBy",
                table: "PartnerBankAccounts",
                column: "DeletedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PartnerBankAccounts_ReferenceCode",
                table: "PartnerBankAccounts",
                column: "ReferenceCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PartnerBankAccounts_UpdatedBy",
                table: "PartnerBankAccounts",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PartnerBankAccounts_VerifiedBy",
                table: "PartnerBankAccounts",
                column: "VerifiedBy");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PartnerBankAccountPrimaries");

            migrationBuilder.DropTable(
                name: "PartnerBankAccounts");

            migrationBuilder.DropTable(
                name: "Banks");
        }
    }
}
