/* =====================================================================
   BayiAI - 03_bolge_ve_vkn_duzeltme.sql
   Daha önce 02_ornek_veri.sql ile kurulmuş veritabanını günceller:
     1) Eksik iki bölgeyi ekler: Doğu Anadolu, Güneydoğu Anadolu
     2) Örnek bayilerin vergi numaralarını, VKN kontrolünden geçen numaralarla değiştirir
        (eski numaralar kontrol basamağına uymadığı için bu bayiler düzenlenip kaydedilemiyordu).
   Birden fazla çalıştırılsa da sorun çıkarmaz: Var olan kaydı tekrar eklemez.
   ===================================================================== */
USE BayiAI;
GO

IF NOT EXISTS (SELECT 1 FROM Bolge WHERE Ad = N'Doğu Anadolu')
    INSERT INTO Bolge (Ad) VALUES (N'Doğu Anadolu');

IF NOT EXISTS (SELECT 1 FROM Bolge WHERE Ad = N'Güneydoğu Anadolu')
    INSERT INTO Bolge (Ad) VALUES (N'Güneydoğu Anadolu');

UPDATE Bayi SET VergiNo = N'2345678909' WHERE VergiNo = N'2345678901';
UPDATE Bayi SET VergiNo = N'3456789014' WHERE VergiNo = N'3456789012';
UPDATE Bayi SET VergiNo = N'4567890128' WHERE VergiNo = N'4567890123';
UPDATE Bayi SET VergiNo = N'5678901233' WHERE VergiNo = N'5678901234';

SELECT Id, Ad FROM Bolge ORDER BY Id;
GO
