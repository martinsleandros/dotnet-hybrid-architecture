-- SQL Server reference schema; not wired into demo host.
CREATE TABLE CustomerLimits(CustomerId nvarchar(100) PRIMARY KEY, AvailableLimit decimal(19,2) NOT NULL CHECK(AvailableLimit>=0));
CREATE TABLE Trades(Id uniqueidentifier PRIMARY KEY, RequestId nvarchar(100) NOT NULL UNIQUE, Fingerprint char(64) NOT NULL, CustomerId nvarchar(100) NOT NULL, Amount decimal(19,2) NOT NULL CHECK(Amount>0), Payload nvarchar(max) NOT NULL);
CREATE TABLE Outbox(Id uniqueidentifier PRIMARY KEY, TradeId uniqueidentifier NOT NULL REFERENCES Trades(Id), Kind nvarchar(100) NOT NULL, Payload nvarchar(max) NOT NULL, SentAt datetimeoffset NULL);
GO
CREATE PROCEDURE dbo.BookTrade @Id uniqueidentifier,@RequestId nvarchar(100),@Fingerprint char(64),@CustomerId nvarchar(100),@Amount decimal(19,2),@Payload nvarchar(max),@Events nvarchar(max) AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 BEGIN TRY
 BEGIN TRAN;
 DECLARE @Old char(64),@OldPayload nvarchar(max);
 SELECT @Old=Fingerprint,@OldPayload=Payload FROM Trades WITH(UPDLOCK,HOLDLOCK) WHERE RequestId=@RequestId;
 IF @Old IS NOT NULL BEGIN
 IF @Old<>@Fingerprint THROW 50001,'Idempotency conflict',1;
 COMMIT; SELECT @OldPayload AS Payload; RETURN;
 END;
 UPDATE CustomerLimits SET AvailableLimit=AvailableLimit-@Amount WHERE CustomerId=@CustomerId AND AvailableLimit>=@Amount AND @Amount>0;
 IF @@ROWCOUNT=0 THROW 50002,'Insufficient limit',1;
 INSERT Trades VALUES(@Id,@RequestId,@Fingerprint,@CustomerId,@Amount,@Payload);
 INSERT Outbox(Id,TradeId,Kind,Payload) SELECT Id,@Id,Kind,Payload FROM OPENJSON(@Events) WITH(Id uniqueidentifier,Kind nvarchar(100),Payload nvarchar(max));
 COMMIT; SELECT @Payload AS Payload;
 END TRY BEGIN CATCH IF @@TRANCOUNT>0 ROLLBACK; THROW; END CATCH
END;
GO
