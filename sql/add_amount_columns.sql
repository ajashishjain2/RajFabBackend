-- Migration: Add Amount columns to models that were missing them
-- For: Competent Person, Competent Equipment, Boiler Certificate Applications

-- CompetentPersonRegistrations
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('CompetentPersonRegistrations') AND name = 'Amount')
BEGIN
    ALTER TABLE CompetentPersonRegistrations ADD Amount DECIMAL(18,2) NOT NULL DEFAULT 0;
END
GO

-- CompetentEquipmentRegistrations
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('CompetentEquipmentRegistrations') AND name = 'Amount')
BEGIN
    ALTER TABLE CompetentEquipmentRegistrations ADD Amount DECIMAL(18,2) NOT NULL DEFAULT 0;
END
GO

-- BoilerCertificateApplications
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('BoilerCertificateApplications') AND name = 'Amount')
BEGIN
    ALTER TABLE BoilerCertificateApplications ADD Amount DECIMAL(18,2) NOT NULL DEFAULT 0;
END
GO
