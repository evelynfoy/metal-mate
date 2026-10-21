using Metal_Mate_MVC.Models;
using Metal_Mate_MVC.Services;
using Microsoft.Extensions.Logging;

namespace AlertGenerator
{
    public interface IAlertGeneratorService
    {
        Task Run();
    }

    public class AlertGeneratorService : IAlertGeneratorService
    {
        private readonly IAlertRequestService _alertRequestService;
        private readonly ILogger<AlertGeneratorService> _logger;
        private readonly IApiService _apiService;

        public AlertGeneratorService(
            IAlertRequestService alertRequestService,
            ILogger<AlertGeneratorService> logger,
            IApiService apiService)
        {
            _alertRequestService = alertRequestService;
            _logger = logger;
            _apiService = apiService;
        }

        public async Task Run()
        {
            try
            {
                var alertRequests = await _alertRequestService.GetAllAlertRequestsAsync();

                var enabledRequests = alertRequests
                    .Where(a => a.IsEnabled)
                    .ToList();

                var priceList = await BuildPriceList(enabledRequests);

            }
            catch (Exception ex)
            {
                _logger.LogError(
                ex,
                "Failed to retrieve alert requests {ExecutionTime}",
                DateTime.UtcNow);
                throw;
            }

        }

        // Call API just once for all requests sharing the same metal/currency combination.
        public async Task<Dictionary<(string Metal, string Currency), SpotPrice>> 
            BuildPriceList(List<AlertRequest> requests)
        {
            var priceList = new Dictionary<(string Metal, string Currency), SpotPrice>();

            var APICallList = requests
                .Select(r => (r.Metal, r.Currency))
                .Distinct()
                .ToList();

            foreach (var (metal, currency) in APICallList)
            {
                try
                {
                    priceList[(metal, currency)] = await _apiService.GetAPIDataAsync<SpotPrice>(
                        $"price/{metal}/{currency}");

                    // Avoid spamming the API
                    await Task.Delay(5000);

                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Error occurred retrieving price for {Metal} in {Currency}",
                        metal,
                        currency);
                }
            }
            return priceList;
        }

    }
}
