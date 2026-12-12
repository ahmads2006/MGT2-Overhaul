using System;

namespace MGT2_OverhaulMod.Core.Events
{
    /// <summary>
    /// Factual domain event published whenever a game is officially released into the market.
    /// Represents an immutable record of a completed release by either the player's studio or an AI studio.
    /// </summary>
    public sealed class GameReleasedEvent
    {
        /// <summary>
        /// Unique numeric identifier of the released game (corresponds to in-game game ID).
        /// </summary>
        public int GameId { get; }

        /// <summary>
        /// Title or display name of the released game.
        /// </summary>
        public string GameTitle { get; }

        /// <summary>
        /// Identifier of the developer studio that created the game.
        /// </summary>
        public int DeveloperId { get; }

        /// <summary>
        /// Identifier of the publishing entity responsible for market distribution.
        /// </summary>
        public int PublisherId { get; }

        /// <summary>
        /// In-game calendar year of release (e.g., 1976+).
        /// </summary>
        public int ReleaseYear { get; }

        /// <summary>
        /// In-game calendar month of release (1 to 12).
        /// </summary>
        public int ReleaseMonth { get; }

        /// <summary>
        /// Indicates whether this game was developed or published by the player's studio.
        /// </summary>
        public bool IsPlayerGame { get; }

        /// <summary>
        /// Constructs an immutable <see cref="GameReleasedEvent"/> payload.
        /// </summary>
        public GameReleasedEvent(
            int gameId,
            string gameTitle,
            int developerId,
            int publisherId,
            int releaseYear,
            int releaseMonth,
            bool isPlayerGame)
        {
            GameId = gameId;
            GameTitle = gameTitle ?? string.Empty;
            DeveloperId = developerId;
            PublisherId = publisherId;
            ReleaseYear = releaseYear;
            ReleaseMonth = releaseMonth;
            IsPlayerGame = isPlayerGame;
        }

        public override string ToString()
        {
            return $"GameReleasedEvent [Id: {GameId}, Title: '{GameTitle}', Dev: {DeveloperId}, Pub: {PublisherId}, Date: {ReleaseYear}/{ReleaseMonth:D2}, Player: {IsPlayerGame}]";
        }
    }

    /// <summary>
    /// Factual domain event published whenever periodic (weekly/monthly) sales numbers are recorded for a game.
    /// Contains financial breakdowns clearly distinguishing gross consumer spending from net studio receipts.
    /// </summary>
    public sealed class GameSalesRecordedEvent
    {
        /// <summary>
        /// Unique numeric identifier of the game for which sales were recorded.
        /// </summary>
        public int GameId { get; }

        /// <summary>
        /// Total software units sold during this reporting cycle.
        /// </summary>
        public long UnitsSold { get; }

        /// <summary>
        /// Total gross revenue generated from consumer purchases at retail price
        /// before any platform cuts, store fees, or publisher shares are deducted.
        /// </summary>
        public long GrossRevenue { get; }

        /// <summary>
        /// Net revenue received by the developer/publisher after platform cuts,
        /// retailer margins, and distribution fees have been deducted.
        /// </summary>
        public long NetRevenue { get; }

        /// <summary>
        /// Week number within the sales cycle (e.g., weeks since launch or calendar week).
        /// </summary>
        public int WeekNumber { get; }

        /// <summary>
        /// In-game calendar year during which this sales record was calculated.
        /// </summary>
        public int Year { get; }

        /// <summary>
        /// In-game calendar month during which this sales record was calculated (1 to 12).
        /// </summary>
        public int Month { get; }

        /// <summary>
        /// Identifier of the specific platform/hardware on which these sales occurred,
        /// or -1 if the record represents an aggregated total across all platforms.
        /// </summary>
        public int PlatformId { get; }

        /// <summary>
        /// Constructs an immutable <see cref="GameSalesRecordedEvent"/> payload.
        /// </summary>
        public GameSalesRecordedEvent(
            int gameId,
            long unitsSold,
            long grossRevenue,
            long netRevenue,
            int weekNumber,
            int year,
            int month,
            int platformId = -1)
        {
            GameId = gameId;
            UnitsSold = unitsSold;
            GrossRevenue = grossRevenue;
            NetRevenue = netRevenue;
            WeekNumber = weekNumber;
            Year = year;
            Month = month;
            PlatformId = platformId;
        }

        public override string ToString()
        {
            return $"GameSalesRecordedEvent [GameId: {GameId}, Units: {UnitsSold}, Gross: ${GrossRevenue:N0}, Net: ${NetRevenue:N0}, Wk: {WeekNumber}, Date: {Year}/{Month:D2}, Platform: {PlatformId}]";
        }
    }

    /// <summary>
    /// Factual domain event published whenever digital/online sales numbers are recorded for a game.
    /// Represents newly detected digital units and gross digital revenue for a specific reporting cycle.
    /// </summary>
    public sealed class DigitalSalesRecordedEvent
    {
        /// <summary>
        /// Unique numeric identifier of the game for which digital sales were recorded.
        /// </summary>
        public int GameId { get; }

        /// <summary>
        /// Exact count of digital software units sold during this reporting cycle.
        /// Guaranteed to be greater than zero.
        /// </summary>
        public long DigitalUnitsSold { get; }

        /// <summary>
        /// Total gross digital revenue generated from digital purchases at the digital retail price
        /// before any store cuts or platform fees are deducted.
        /// </summary>
        public decimal GrossDigitalRevenue { get; }

        /// <summary>
        /// Digital retail price per unit in USD (from verkaufspreis[3] or standard price fallback).
        /// </summary>
        public int RetailPrice { get; }

        /// <summary>
        /// Week number within the game's sales cycle (weeks on market).
        /// </summary>
        public int WeekNumber { get; }

        /// <summary>
        /// In-game calendar year during which this sales record was calculated.
        /// </summary>
        public int Year { get; }

        /// <summary>
        /// In-game calendar month during which this sales record was calculated (1 to 12).
        /// </summary>
        public int Month { get; }

        /// <summary>
        /// Constructs an immutable <see cref="DigitalSalesRecordedEvent"/> payload.
        /// </summary>
        public DigitalSalesRecordedEvent(
            int gameId,
            long digitalUnitsSold,
            decimal grossDigitalRevenue,
            int retailPrice,
            int weekNumber,
            int year,
            int month)
        {
            GameId = gameId;
            DigitalUnitsSold = digitalUnitsSold;
            GrossDigitalRevenue = grossDigitalRevenue;
            RetailPrice = retailPrice;
            WeekNumber = weekNumber;
            Year = year;
            Month = month;
        }

        public override string ToString()
        {
            return $"DigitalSalesRecordedEvent [GameId: {GameId}, DigitalUnits: {DigitalUnitsSold:N0}, GrossRev: ${GrossDigitalRevenue:N0}, Price: ${RetailPrice}, Wk: {WeekNumber}, Date: {Year}/{Month:D2}]";
        }
    }
}

