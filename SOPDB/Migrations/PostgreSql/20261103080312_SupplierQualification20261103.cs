using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class SupplierQualification20261103 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SupplierQualificationReviews",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    SupplierId = table.Column<Guid>(type: "uuid", nullable: false),
                    BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                    RevisionNumber = table.Column<int>(type: "integer", nullable: false),
                    PreviousReviewId = table.Column<Guid>(type: "uuid", nullable: true),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ValidFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    ValidTo = table.Column<DateOnly>(type: "date", nullable: false),
                    CriteriaJson = table.Column<string>(type: "text", nullable: false),
                    Summary = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    IdempotencyKey = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    CreateRequestHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    SubmittedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    SubmittedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    DecidedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DecidedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierQualificationReviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierQualificationReviews_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierQualificationReviews_BusinessPartners_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "BusinessPartners",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierQualificationReviews_SupplierQualificationReviews_P~",
                        column: x => x.PreviousReviewId,
                        principalTable: "SupplierQualificationReviews",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierQualificationReviews_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierQualificationReviews_Users_DecidedBy",
                        column: x => x.DecidedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierQualificationReviews_Users_SubmittedBy",
                        column: x => x.SubmittedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierQualificationReviews_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SupplierQualificationDecisions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SupplierId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReviewId = table.Column<Guid>(type: "uuid", nullable: true),
                    Action = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    FromStatus = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    ToStatus = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Comment = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    OccurredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DocumentVersion = table.Column<long>(type: "bigint", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    WorkflowInstanceId = table.Column<Guid>(type: "uuid", nullable: true),
                    RequestHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierQualificationDecisions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierQualificationDecisions_BusinessPartners_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "BusinessPartners",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierQualificationDecisions_SupplierQualificationReviews~",
                        column: x => x.ReviewId,
                        principalTable: "SupplierQualificationReviews",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierQualificationDecisions_Users_ActorId",
                        column: x => x.ActorId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierQualificationDecisions_WorkflowInstances_WorkflowIn~",
                        column: x => x.WorkflowInstanceId,
                        principalTable: "WorkflowInstances",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SupplierQualifications",
                columns: table => new
                {
                    SupplierId = table.Column<Guid>(type: "uuid", nullable: false),
                    CurrentReviewId = table.Column<Guid>(type: "uuid", nullable: true),
                    ApprovedReviewId = table.Column<Guid>(type: "uuid", nullable: true),
                    LastRevisionNumber = table.Column<int>(type: "integer", nullable: false),
                    IsSuspended = table.Column<bool>(type: "boolean", nullable: false),
                    SuspensionReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    SuspendedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    SuspendedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierQualifications", x => x.SupplierId);
                    table.ForeignKey(
                        name: "FK_SupplierQualifications_BusinessPartners_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "BusinessPartners",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierQualifications_SupplierQualificationReviews_Approve~",
                        column: x => x.ApprovedReviewId,
                        principalTable: "SupplierQualificationReviews",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierQualifications_SupplierQualificationReviews_Current~",
                        column: x => x.CurrentReviewId,
                        principalTable: "SupplierQualificationReviews",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierQualifications_Users_SuspendedBy",
                        column: x => x.SuspendedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierQualifications_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierQualificationDecisions_ActorId_IdempotencyKey",
                table: "SupplierQualificationDecisions",
                columns: new[] { "ActorId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierQualificationDecisions_ReviewId",
                table: "SupplierQualificationDecisions",
                column: "ReviewId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierQualificationDecisions_SupplierId_OccurredAt",
                table: "SupplierQualificationDecisions",
                columns: new[] { "SupplierId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierQualificationDecisions_WorkflowInstanceId",
                table: "SupplierQualificationDecisions",
                column: "WorkflowInstanceId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierQualificationReviews_BranchId",
                table: "SupplierQualificationReviews",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierQualificationReviews_CreatedBy_IdempotencyKey",
                table: "SupplierQualificationReviews",
                columns: new[] { "CreatedBy", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierQualificationReviews_DecidedBy",
                table: "SupplierQualificationReviews",
                column: "DecidedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierQualificationReviews_Number",
                table: "SupplierQualificationReviews",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierQualificationReviews_PreviousReviewId",
                table: "SupplierQualificationReviews",
                column: "PreviousReviewId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierQualificationReviews_SubmittedBy",
                table: "SupplierQualificationReviews",
                column: "SubmittedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierQualificationReviews_SupplierId_RevisionNumber",
                table: "SupplierQualificationReviews",
                columns: new[] { "SupplierId", "RevisionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierQualificationReviews_UpdatedBy",
                table: "SupplierQualificationReviews",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierQualifications_ApprovedReviewId",
                table: "SupplierQualifications",
                column: "ApprovedReviewId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierQualifications_CurrentReviewId",
                table: "SupplierQualifications",
                column: "CurrentReviewId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierQualifications_SuspendedBy",
                table: "SupplierQualifications",
                column: "SuspendedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierQualifications_UpdatedBy",
                table: "SupplierQualifications",
                column: "UpdatedBy");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SupplierQualificationDecisions");

            migrationBuilder.DropTable(
                name: "SupplierQualifications");

            migrationBuilder.DropTable(
                name: "SupplierQualificationReviews");
        }
    }
}
