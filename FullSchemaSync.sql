-- ============================================================================
-- FULL SCHEMA SYNC SCRIPT
-- Date: 2026-04-20
-- Purpose: Synchronize database schema with EF model - adds missing tables
--          and missing columns. All operations are idempotent (IF NOT EXISTS).
-- ============================================================================

SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

-- ============================================================================
-- SECTION 1: CREATE MISSING TABLES (exist in DB schema but not yet created)
-- ============================================================================

-- 1.1 SubDivisions
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'SubDivisions')
BEGIN
    CREATE TABLE [dbo].[SubDivisions](
        [Id] [uniqueidentifier] NOT NULL,
        [Name] [nvarchar](max) NOT NULL,
        [NameHindi] [nvarchar](max) NOT NULL,
        [DistrictId] [uniqueidentifier] NOT NULL,
    PRIMARY KEY CLUSTERED ([Id] ASC)
    ) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY];
END
GO

-- 1.2 FeeStructure
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'FeeStructure')
BEGIN
    CREATE TABLE [dbo].[FeeStructure](
        [Id] [int] IDENTITY(1,1) NOT NULL,
        [FormCategory] [varchar](150) NOT NULL,
        [CategorySubType] [varchar](150) NULL,
        [FormType] [varchar](150) NOT NULL,
        [MinHPInstalled] [bigint] NOT NULL,
        [MaxHPInstalled] [bigint] NOT NULL,
        [MinPerson] [bigint] NOT NULL,
        [MaxPerson] [bigint] NOT NULL,
        [BaseFees] [decimal](18, 2) NOT NULL,
        [AmendmentFees] [decimal](18, 2) NOT NULL,
        [FirstTimeRegistrationExtraFees] [decimal](18, 2) NOT NULL,
        [LicenseLateFees] [decimal](18, 2) NOT NULL,
        [TransmittingFees] [decimal](18, 2) NOT NULL,
        [CreatedAt] [datetime2](7) NOT NULL,
    PRIMARY KEY CLUSTERED ([Id] ASC)
    ) ON [PRIMARY];
END
GO

-- 1.3 ApplicationApprovalHistory
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'ApplicationApprovalHistory')
BEGIN
    CREATE TABLE [dbo].[ApplicationApprovalHistory](
        [Id] [int] IDENTITY(1,1) NOT NULL,
        [ApplicationRegistrationId] [nvarchar](50) NOT NULL,
        [ApplicationApprovalRequestId] [int] NULL,
        [ApplicationWorkFlowLevelId] [uniqueidentifier] NULL,
        [Status] [nvarchar](50) NULL,
        [Remarks] [nvarchar](500) NULL,
        [CreatedDate] [datetime] NOT NULL,
        [UpdatedDate] [datetime] NOT NULL,
    PRIMARY KEY CLUSTERED ([Id] ASC)
    ) ON [PRIMARY];
END
GO

-- 1.4 UserPrivileges
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'UserPrivileges')
BEGIN
    CREATE TABLE [dbo].[UserPrivileges](
        [UserId] [uniqueidentifier] NOT NULL,
        [PrivilegeId] [uniqueidentifier] NOT NULL,
        [UserId1] [uniqueidentifier] NULL,
    CONSTRAINT [PK_UserPrivileges] PRIMARY KEY CLUSTERED ([UserId] ASC, [PrivilegeId] ASC)
    ) ON [PRIMARY];
END
GO

-- 1.5 CommencementCessations
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'CommencementCessations')
BEGIN
    CREATE TABLE [dbo].[CommencementCessations](
        [Id] [uniqueidentifier] NOT NULL,
        [ApplicationType] [nvarchar](50) NOT NULL,
        [EstablishmentRegistrationId] [nvarchar](100) NULL,
        [EstablishmentDetailId] [uniqueidentifier] NULL,
        [MainOwnerDetailId] [uniqueidentifier] NULL,
        [CommunicationAddressDivisionId] [nvarchar](50) NOT NULL,
        [CommunicationAddressDistrictId] [nvarchar](50) NOT NULL,
        [CommunicationAddressAreaId] [nvarchar](50) NOT NULL,
        [CommunicationAddress] [nvarchar](50) NOT NULL,
        [CommunicationAddressPincode] [nvarchar](50) NOT NULL,
        [NatureOfWork] [nvarchar](255) NOT NULL,
        [CessationIntimationRegistrationNo] [nvarchar](50) NULL,
        [CessationIntimationDate] [datetime] NULL,
        [CessationIntimationEffectiveDate] [datetime] NULL,
        [ApproxDurationOfWork] [nvarchar](50) NOT NULL,
        [Status] [nvarchar](50) NOT NULL,
        [CreatedDate] [datetime] NOT NULL,
        [UpdatedDate] [datetime] NOT NULL,
    PRIMARY KEY CLUSTERED ([Id] ASC)
    ) ON [PRIMARY];
END
GO

-- 1.6 FactoryMapHazardousChemicals
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'FactoryMapHazardousChemicals')
BEGIN
    CREATE TABLE [dbo].[FactoryMapHazardousChemicals](
        [Id] [nvarchar](450) NOT NULL,
        [FactoryMapApprovalId] [nvarchar](450) NOT NULL,
        [ChemicalName] [nvarchar](200) NOT NULL,
        [ChemicalType] [nvarchar](200) NOT NULL,
        [Comments] [nvarchar](1000) NULL,
        [CreatedAt] [datetime2](7) NOT NULL,
    PRIMARY KEY CLUSTERED ([Id] ASC)
    ) ON [PRIMARY];
END
GO

-- 1.7 BoilerCertificateApplications (EF model, not in original DB dump)
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'BoilerCertificateApplications')
BEGIN
    CREATE TABLE [dbo].[BoilerCertificateApplications](
        [Id] [uniqueidentifier] NOT NULL DEFAULT NEWID(),
        [ApplicationId] [nvarchar](100) NOT NULL,
        [CertificateType] [nvarchar](50) NOT NULL,
        [UserId] [uniqueidentifier] NOT NULL,
        [DataJson] [nvarchar](max) NOT NULL DEFAULT '{}',
        [Status] [nvarchar](20) NOT NULL DEFAULT 'Submitted',
        [CreatedAt] [datetime2](7) NOT NULL DEFAULT GETUTCDATE(),
        [UpdatedAt] [datetime2](7) NULL,
    PRIMARY KEY CLUSTERED ([Id] ASC)
    ) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY];
END
GO

-- 1.8 BoilerManufactureClosures (EF model, not in original DB dump)
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'BoilerManufactureClosures')
BEGIN
    CREATE TABLE [dbo].[BoilerManufactureClosures](
        [Id] [uniqueidentifier] NOT NULL DEFAULT NEWID(),
        [ManufactureRegistrationNo] [nvarchar](max) NOT NULL,
        [ApplicationId] [nvarchar](max) NULL,
        [ClosureReason] [nvarchar](max) NOT NULL,
        [ClosureDate] [datetime2](7) NOT NULL,
        [Remarks] [nvarchar](max) NULL,
        [DocumentPath] [nvarchar](max) NULL,
        [Type] [nvarchar](max) NULL DEFAULT 'close',
        [IsActive] [bit] NOT NULL DEFAULT 1,
        [Status] [nvarchar](max) NOT NULL DEFAULT 'Pending',
        [CreatedAt] [datetime2](7) NOT NULL DEFAULT GETUTCDATE(),
        [UpdatedAt] [datetime2](7) NULL,
    PRIMARY KEY CLUSTERED ([Id] ASC)
    ) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY];
END
GO

-- 1.9 BoilerRepairerClosures (EF model, not in original DB dump)
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'BoilerRepairerClosures')
BEGIN
    CREATE TABLE [dbo].[BoilerRepairerClosures](
        [Id] [uniqueidentifier] NOT NULL DEFAULT NEWID(),
        [RepairerRegistrationNo] [nvarchar](max) NOT NULL,
        [ApplicationId] [nvarchar](max) NULL,
        [ClosureReason] [nvarchar](max) NOT NULL,
        [ClosureDate] [datetime2](7) NOT NULL,
        [Remarks] [nvarchar](max) NULL,
        [DocumentPath] [nvarchar](max) NULL,
        [Type] [nvarchar](max) NULL,
        [Status] [nvarchar](max) NOT NULL DEFAULT 'Pending',
        [IsActive] [bit] NOT NULL DEFAULT 1,
        [CreatedAt] [datetime2](7) NOT NULL DEFAULT GETUTCDATE(),
        [UpdatedAt] [datetime2](7) NULL,
    PRIMARY KEY CLUSTERED ([Id] ASC)
    ) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY];
END
GO

-- 1.10 SteamPipeLineClosures (EF model, not in original DB dump)
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'SteamPipeLineClosures')
BEGIN
    CREATE TABLE [dbo].[SteamPipeLineClosures](
        [Id] [uniqueidentifier] NOT NULL DEFAULT NEWID(),
        [ApplicationId] [nvarchar](max) NOT NULL,
        [SteamPipeLineRegistrationNo] [nvarchar](max) NOT NULL,
        [ReasonForClosure] [nvarchar](max) NULL,
        [SupportingDocumentPath] [nvarchar](max) NULL,
        [Type] [nvarchar](max) NOT NULL DEFAULT 'close',
        [Version] [decimal](18, 2) NOT NULL DEFAULT 0,
        [Status] [nvarchar](max) NOT NULL DEFAULT 'Pending',
        [IsActive] [bit] NOT NULL DEFAULT 1,
        [CreatedAt] [datetime2](7) NOT NULL DEFAULT GETUTCDATE(),
        [UpdatedAt] [datetime2](7) NOT NULL DEFAULT GETUTCDATE(),
    PRIMARY KEY CLUSTERED ([Id] ASC)
    ) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY];
END
GO

-- 1.11 RegisteredBoilerNews (EF model, not in original DB dump)
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'RegisteredBoilerNews')
BEGIN
    CREATE TABLE [dbo].[RegisteredBoilerNews](
        [Id] [uniqueidentifier] NOT NULL DEFAULT NEWID(),
        [UserId] [uniqueidentifier] NULL,
        [FactoryName] [nvarchar](max) NOT NULL,
        [FactoryRegistrationNumber] [nvarchar](max) NOT NULL,
        [OwnerName] [nvarchar](max) NULL,
        [ErectionType] [nvarchar](max) NULL,
        [DivisionId] [uniqueidentifier] NOT NULL,
        [DistrictId] [uniqueidentifier] NOT NULL,
        [AreaId] [uniqueidentifier] NOT NULL,
        [AddressLine1] [nvarchar](max) NULL,
        [AddressLine2] [nvarchar](max) NULL,
        [Email] [nvarchar](max) NULL,
        [ApplicationId] [uniqueidentifier] NULL,
        [BoilerRegistrationNo] [nvarchar](max) NULL,
        [Pincode] [nvarchar](max) NULL,
        [MobileNo] [nvarchar](max) NULL,
        [MakerNo] [nvarchar](max) NULL,
        [MakerName] [nvarchar](max) NULL,
        [MakerAddress] [nvarchar](max) NULL,
        [YearOfMake] [int] NULL,
        [HeatingSurfaceArea] [decimal](18, 2) NULL,
        [EvaporationCapacity] [decimal](18, 2) NULL,
        [IntendedWorkingPressure] [decimal](18, 2) NULL,
        [BoilerType] [nvarchar](max) NULL,
        [Type] [nvarchar](max) NULL,
        [RepairModificationName] [nvarchar](max) NULL,
        [RepairModificationAddress] [nvarchar](max) NULL,
        [RepairModificationType] [nvarchar](max) NULL,
        [BoilerClosureOrTransferType] [nvarchar](max) NULL,
        [ClosureOrTransferDate] [datetime2](7) NULL,
        [ClosureOrTransferDocument] [nvarchar](max) NULL,
        [ClosureOrTransferRemarks] [nvarchar](max) NULL,
        [IsActive] [bit] NOT NULL DEFAULT 1,
        [Version] [decimal](18, 2) NOT NULL DEFAULT 1.0,
        [Status] [nvarchar](max) NOT NULL DEFAULT 'Pending',
        [CreatedAt] [datetime2](7) NOT NULL DEFAULT GETUTCDATE(),
        [UpdatedAt] [datetime2](7) NOT NULL DEFAULT GETUTCDATE(),
    PRIMARY KEY CLUSTERED ([Id] ASC)
    ) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY];
END
GO

-- 1.12 FactoryTypes_Old (EF model FactoryTypeOld, not in original DB dump)
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'FactoryTypes_Old')
BEGIN
    CREATE TABLE [dbo].[FactoryTypes_Old](
        [Id] [uniqueidentifier] NOT NULL DEFAULT NEWID(),
        [Name] [nvarchar](max) NOT NULL,
        [Description] [nvarchar](max) NULL,
        [IsActive] [bit] NOT NULL DEFAULT 1,
    PRIMARY KEY CLUSTERED ([Id] ASC)
    ) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY];
END
GO

-- 1.13 FeeResults (EF model, not in original DB dump)
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'FeeResults')
BEGIN
    CREATE TABLE [dbo].[FeeResults](
        [Id] [int] IDENTITY(1,1) NOT NULL,
        [ApplicationId] [nvarchar](450) NULL,
        [FeeAmount] [decimal](18, 2) NOT NULL DEFAULT 0,
        [FeeType] [nvarchar](100) NULL,
        [CalculatedAt] [datetime2](7) NOT NULL DEFAULT GETUTCDATE(),
    PRIMARY KEY CLUSTERED ([Id] ASC)
    ) ON [PRIMARY];
END
GO

-- ============================================================================
-- SECTION 2: ADD MISSING COLUMNS TO EXISTING TABLES
-- ============================================================================

-- 2.1 EstablishmentRegistrations - Add Place
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'EstablishmentRegistrations' AND COLUMN_NAME = 'Place')
BEGIN
    ALTER TABLE [dbo].[EstablishmentRegistrations] ADD [Place] [nvarchar](100) NULL;
END
GO

-- 2.2 PersonDetails - Add FatherOrHusbandName
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'PersonDetails' AND COLUMN_NAME = 'FatherOrHusbandName')
BEGIN
    ALTER TABLE [dbo].[PersonDetails] ADD [FatherOrHusbandName] [nvarchar](200) NULL;
END
GO

-- 2.3 Divisions - Add NameHindi
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Divisions' AND COLUMN_NAME = 'Namehindi')
BEGIN
    ALTER TABLE [dbo].[Divisions] ADD [Namehindi] [nvarchar](100) NULL;
END
GO

-- 2.4 Districts - Add NameHindi
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Districts' AND COLUMN_NAME = 'NameHindi')
BEGIN
    ALTER TABLE [dbo].[Districts] ADD [NameHindi] [nvarchar](max) NULL;
END
GO

-- 2.5 Cities - Add NameHindi
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Cities' AND COLUMN_NAME = 'NameHindi')
BEGIN
    ALTER TABLE [dbo].[Cities] ADD [NameHindi] [nvarchar](max) NULL;
END
GO

-- 2.6 ProcessDocuments - Add ProcessTypeId
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'ProcessDocuments' AND COLUMN_NAME = 'ProcessTypeId')
BEGIN
    ALTER TABLE [dbo].[ProcessDocuments] ADD [ProcessTypeId] [nvarchar](max) NOT NULL DEFAULT '';
END
GO

-- 2.7 FactoryMapRawMaterials - Add Remarks, StorageMethod, CASNumber
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'FactoryMapRawMaterials' AND COLUMN_NAME = 'Remarks')
BEGIN
    ALTER TABLE [dbo].[FactoryMapRawMaterials] ADD [Remarks] [nvarchar](500) NULL;
END
GO

IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'FactoryMapRawMaterials' AND COLUMN_NAME = 'StorageMethod')
BEGIN
    ALTER TABLE [dbo].[FactoryMapRawMaterials] ADD [StorageMethod] [nvarchar](100) NULL;
END
GO

IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'FactoryMapRawMaterials' AND COLUMN_NAME = 'CASNumber')
BEGIN
    ALTER TABLE [dbo].[FactoryMapRawMaterials] ADD [CASNumber] [nvarchar](100) NULL;
END
GO

-- 2.8 FactoryMapIntermediateProducts - Add ProcessStage, Remarks
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'FactoryMapIntermediateProducts' AND COLUMN_NAME = 'ProcessStage')
BEGIN
    ALTER TABLE [dbo].[FactoryMapIntermediateProducts] ADD [ProcessStage] [nvarchar](500) NULL;
END
GO

IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'FactoryMapIntermediateProducts' AND COLUMN_NAME = 'Remarks')
BEGIN
    ALTER TABLE [dbo].[FactoryMapIntermediateProducts] ADD [Remarks] [nvarchar](500) NULL;
END
GO

-- 2.9 FactoryMapFinishGoods - Add MaxStorageQuantity
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'FactoryMapFinishGoods' AND COLUMN_NAME = 'MaxStorageQuantity')
BEGIN
    ALTER TABLE [dbo].[FactoryMapFinishGoods] ADD [MaxStorageQuantity] [nvarchar](50) NULL;
END
GO

-- 2.10 ApplicationHistories - Add ApplicationId, ESignPrnNumber, IsESignCompleted
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'ApplicationHistories' AND COLUMN_NAME = 'ApplicationId')
BEGIN
    ALTER TABLE [dbo].[ApplicationHistories] ADD [ApplicationId] [nvarchar](450) NOT NULL DEFAULT '';
END
GO

IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'ApplicationHistories' AND COLUMN_NAME = 'ESignPrnNumber')
BEGIN
    ALTER TABLE [dbo].[ApplicationHistories] ADD [ESignPrnNumber] [nvarchar](100) NULL;
END
GO

IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'ApplicationHistories' AND COLUMN_NAME = 'IsESignCompleted')
BEGIN
    ALTER TABLE [dbo].[ApplicationHistories] ADD [IsESignCompleted] [bit] NOT NULL DEFAULT 0;
END
GO

-- 2.11 BoilerSpecifications - Add missing columns
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'BoilerSpecifications' AND COLUMN_NAME = 'ManufacturedDate')
BEGIN
    ALTER TABLE [dbo].[BoilerSpecifications] ADD [ManufacturedDate] [datetime2](7) NULL;
END
GO

IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'BoilerSpecifications' AND COLUMN_NAME = 'SuperheatedSteamTemperature')
BEGIN
    ALTER TABLE [dbo].[BoilerSpecifications] ADD [SuperheatedSteamTemperature] [decimal](18, 2) NULL;
END
GO

IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'BoilerSpecifications' AND COLUMN_NAME = 'ManufacturerName')
BEGIN
    ALTER TABLE [dbo].[BoilerSpecifications] ADD [ManufacturerName] [nvarchar](200) NULL;
END
GO

IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'BoilerSpecifications' AND COLUMN_NAME = 'EvaporationCapacity')
BEGIN
    ALTER TABLE [dbo].[BoilerSpecifications] ADD [EvaporationCapacity] [decimal](18, 2) NULL;
END
GO

IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'BoilerSpecifications' AND COLUMN_NAME = 'RatedCapacity')
BEGIN
    ALTER TABLE [dbo].[BoilerSpecifications] ADD [RatedCapacity] [decimal](18, 2) NULL;
END
GO

IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'BoilerSpecifications' AND COLUMN_NAME = 'Model')
BEGIN
    ALTER TABLE [dbo].[BoilerSpecifications] ADD [Model] [nvarchar](100) NULL;
END
GO

IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'BoilerSpecifications' AND COLUMN_NAME = 'SuperheatedSteamPressure')
BEGIN
    ALTER TABLE [dbo].[BoilerSpecifications] ADD [SuperheatedSteamPressure] [decimal](18, 2) NULL;
END
GO

-- 2.12 BoilerLocations - Add NearestPoliceStation, NearestRailwayStation, State
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'BoilerLocations' AND COLUMN_NAME = 'NearestPoliceStation')
BEGIN
    ALTER TABLE [dbo].[BoilerLocations] ADD [NearestPoliceStation] [nvarchar](200) NULL;
END
GO

IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'BoilerLocations' AND COLUMN_NAME = 'NearestRailwayStation')
BEGIN
    ALTER TABLE [dbo].[BoilerLocations] ADD [NearestRailwayStation] [nvarchar](200) NULL;
END
GO

IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'BoilerLocations' AND COLUMN_NAME = 'State')
BEGIN
    ALTER TABLE [dbo].[BoilerLocations] ADD [State] [nvarchar](100) NULL;
END
GO

-- 2.13 SteamPipeLineApplications - Add ApplicationPDFUrl, IsESignCompleted, IsPaymentCompleted
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'SteamPipeLineApplications' AND COLUMN_NAME = 'ApplicationPDFUrl')
BEGIN
    ALTER TABLE [dbo].[SteamPipeLineApplications] ADD [ApplicationPDFUrl] [nvarchar](500) NULL;
END
GO

IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'SteamPipeLineApplications' AND COLUMN_NAME = 'IsESignCompleted')
BEGIN
    ALTER TABLE [dbo].[SteamPipeLineApplications] ADD [IsESignCompleted] [bit] NOT NULL DEFAULT 0;
END
GO

IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'SteamPipeLineApplications' AND COLUMN_NAME = 'IsPaymentCompleted')
BEGIN
    ALTER TABLE [dbo].[SteamPipeLineApplications] ADD [IsPaymentCompleted] [bit] NOT NULL DEFAULT 0;
END
GO

-- 2.14 FactoryLicenses - Add ApplicationId
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'FactoryLicenses' AND COLUMN_NAME = 'ApplicationId')
BEGIN
    ALTER TABLE [dbo].[FactoryLicenses] ADD [ApplicationId] [nvarchar](50) NOT NULL DEFAULT '';
END
GO

-- 2.15 BoilerRepairModifications - Add RenewalApplicationId
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'BoilerRepairModifications' AND COLUMN_NAME = 'RenewalApplicationId')
BEGIN
    ALTER TABLE [dbo].[BoilerRepairModifications] ADD [RenewalApplicationId] [nvarchar](50) NOT NULL DEFAULT '';
END
GO

-- 2.16 BoilerManufactureRegistrations - Add BmClassification, DetailInternalQualityjson
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'BoilerManufactureRegistrations' AND COLUMN_NAME = 'BmClassification')
BEGIN
    ALTER TABLE [dbo].[BoilerManufactureRegistrations] ADD [BmClassification] [nvarchar](255) NULL;
END
GO

IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'BoilerManufactureRegistrations' AND COLUMN_NAME = 'DetailInternalQualityjson')
BEGIN
    ALTER TABLE [dbo].[BoilerManufactureRegistrations] ADD [DetailInternalQualityjson] [nvarchar](max) NULL;
END
GO

-- 2.17 BoilerFees - Add Fees, MaxHeatingSurfaceArea
IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'BoilerFees' AND COLUMN_NAME = 'Fees')
BEGIN
    ALTER TABLE [dbo].[BoilerFees] ADD [Fees] [decimal](10, 2) NOT NULL DEFAULT 0;
END
GO

IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'BoilerFees' AND COLUMN_NAME = 'MaxHeatingSurfaceArea')
BEGIN
    ALTER TABLE [dbo].[BoilerFees] ADD [MaxHeatingSurfaceArea] [decimal](10, 2) NOT NULL DEFAULT 0;
END
GO

-- ============================================================================
-- SECTION 3: TABLE NAME MAPPING FIX
-- Ensure BoilerDrawingRegistrations exists (EF model BoilerDrawingApplication
-- maps to this table via ToTable("BoilerDrawingRegistrations"))
-- ============================================================================
-- No action needed - table already exists in DB as BoilerDrawingRegistrations.
-- EF model has been updated with .ToTable("BoilerDrawingRegistrations").

-- ============================================================================
-- END OF SYNC SCRIPT
-- ============================================================================
PRINT 'Schema sync completed successfully.'
GO
