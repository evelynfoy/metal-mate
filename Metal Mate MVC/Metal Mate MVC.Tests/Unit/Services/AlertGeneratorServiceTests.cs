using AlertGenerator;
using Metal_Mate_MVC.Models;
using Metal_Mate_MVC.Services;
using Metal_Mate_MVC.Tests.Unit.SetUp;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Moq;
using System.Security.Claims;

namespace Metal_Mate_MVC.Tests.Unit.Services
{
    public class AlertGeneratorServiceTests
    {
        private readonly Mock<IAlertRequestService> _alertRequestServiceMock;
        private readonly Mock<ILogger<AlertGeneratorService>> _loggerMock;
        private readonly Mock<IApiService> _apiServiceMock;
        private readonly Mock<UserManager<ApplicationUser>> _userManagerMock;

        private readonly AlertGeneratorService _service;


        public AlertGeneratorServiceTests()
        {
            _loggerMock = new Mock<ILogger<AlertGeneratorService>>();
            _alertRequestServiceMock = new Mock<IAlertRequestService>();
            _apiServiceMock = new Mock<IApiService>();
            _userManagerMock = SetUpMocks.CreateUserManagerMock();

            _service = new AlertGeneratorService(
                _alertRequestServiceMock.Object,
                _loggerMock.Object, 
                _apiServiceMock.Object);
        }

        // Happy path - Runs successfully 
        // Test that the service runs successfully and calls the API service exactly twice.
        // One request is for GBP which is disabled. No other request has this currency/metal
        // combination so it should never be called. There are two other curreny/metal combinations 
        // across 3 requests so the API service should only be called for those two.
        // This tests that the price list is built correctly.
        [Fact]
        public async Task Run_CompletesSuccessfully()
        {

            // Arrange
            // Mock authenticated user - user1
            var user = new ApplicationUser { Id = "user1" };

            _userManagerMock
                .Setup(s => s.GetUserAsync(It.IsAny<ClaimsPrincipal>()))
                .ReturnsAsync(user);

            // Mock authenticated user - user2
            var user2 = new ApplicationUser { Id = "user2" };

            _userManagerMock
                .Setup(s => s.GetUserAsync(It.IsAny<ClaimsPrincipal>()))
                .ReturnsAsync(user2);

            // Mock the alert request service to return a list with alert requests for two users.
            // One of the alert requests is disabled and has a unique currency,
            // and one enabled request has a different currency.
            var alertRequest1 = SetUpTestDB.CreateUserAlertRequest(user);
            var alertRequest2 = SetUpTestDB.CreateUserAlertRequest(user);
            alertRequest2.IsEnabled = false; // Disabled alert request
            alertRequest2.Currency = "GBP"; // Different currency

            var alertRequest3 = SetUpTestDB.CreateUserAlertRequest(user2);
            var alertRequest4 = SetUpTestDB.CreateUserAlertRequest(user2);
            alertRequest3.Currency = "EUR"; // Different currency

            var alertRequests = new List<AlertRequest> { alertRequest1, alertRequest2, alertRequest3, alertRequest4 };

            _alertRequestServiceMock
                .Setup(s => s.GetAllAlertRequestsAsync())
                .ReturnsAsync(alertRequests);

            // Mock the API service to return a valid SpotPrice object for the default values (XAU/EUR)
            _apiServiceMock
                       .Setup(s => s.GetAPIDataAsync<SpotPrice>("price/XAU/EUR"))
                       .ReturnsAsync(new SpotPrice
                       {
                           Name = "Gold",
                           UpdatedAtReadable = "a few minutes ago",
                           UpdatedAt = DateTime.UtcNow,
                           CurrencySymbol = "€",
                           ExchangeRate = .89f,
                           Symbol = "XAU",
                           Currency = "EUR",
                           Price = 3500.00f
                       });

            // Mock the API service to return a valid SpotPrice object for the default values (XAU/USD)
            _apiServiceMock
                .Setup(s => s.GetAPIDataAsync<SpotPrice>("price/XAU/USD"))
                .ReturnsAsync(new SpotPrice
                {
                    Name = "Gold",
                    UpdatedAtReadable = "a few minutes ago",
                    UpdatedAt = DateTime.UtcNow,
                    CurrencySymbol = "$",
                    ExchangeRate = 1.00f,
                    Symbol = "XAU",
                    Currency = "USD",
                    Price = 4121.00f
                });

            // Act
            await _service.Run();

            // Assert
            _alertRequestServiceMock.Verify(
                s => s.GetAllAlertRequestsAsync(),
                Times.Once);

            _apiServiceMock.Verify(
                s => s.GetAPIDataAsync<SpotPrice>("price/XAU/USD"),
                Times.Once);

            _apiServiceMock.Verify(
                s => s.GetAPIDataAsync<SpotPrice>("price/XAU/EUR"),
                Times.Once);

            _apiServiceMock.Verify(
                s => s.GetAPIDataAsync<SpotPrice>("price/XAU/GBP"),
                Times.Never );

        }

        // The service should not stop on account of one API call failing.
        // It should log the exception and continue processing the other requests.
        [Fact]
        public async Task Run_LogsAPIExceptionAndContinues()
        {

            // Arrange
            var exception = new Exception("API unavailable");

            var user = new ApplicationUser { Id = "user1" };

            _userManagerMock
                .Setup(s => s.GetUserAsync(It.IsAny<ClaimsPrincipal>()))
                .ReturnsAsync(user);

            var alertRequest1 = SetUpTestDB.CreateUserAlertRequest(user);

            var alertRequests = new List<AlertRequest> { alertRequest1 };

            _alertRequestServiceMock
                .Setup(s => s.GetAllAlertRequestsAsync())
                .ReturnsAsync(alertRequests);

            // Mock the API service to return a valid SpotPrice object for the default values (XAU/EUR)
            _apiServiceMock
                        .Setup(s => s.GetAPIDataAsync<SpotPrice>("price/XAU/USD"))
                        .ThrowsAsync(new Exception("An error ocurred"));

            // Act
            await _service.Run();

            // Assert
            _loggerMock.Verify(
               s => s.Log(
                   LogLevel.Error,
                   It.IsAny<EventId>(),
                   It.IsAny<It.IsAnyType>(),
                   It.IsAny<Exception>(),
                   It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
                   Times.Once);
        }

    }
}
