using Newtonsoft.Json.Linq;
using System;
using System.Net.Http;
using System.Threading.Tasks;

namespace CrimeDataService
{
    public class Service1 : IService1
    {
        private static readonly HttpClient client = new HttpClient();

        public async Task<string> CrimeData(decimal latitude, decimal longitude)
        {
            try
            {
                // get state abbreviation for fbi url
                // and name for offenses
                string apiKey = "E1E79EBC9D2E4E47A3C6CFB86DABC24B";
                string geoUrl = $"https://pcmiler.alk.com/apis/rest/v1.0/Service.svc/locations/reverse?Coords={longitude}%2C{latitude}&authToken={apiKey}";
                string geoResponse = await client.GetStringAsync(geoUrl);
                JObject geoObj = JObject.Parse(geoResponse);

                string state = geoObj["Address"]?["State"]?.ToString(); // state abbreviation
                string stateName = geoObj["Address"]?["StateName"]?.ToString(); // state name

                if (string.IsNullOrEmpty(state) || string.IsNullOrEmpty(stateName))
                    return $"Unable to find crime data for {stateName}. Try different coordinates.";

                string fbiKey = "fK5ddK4OOTBznAnyK3IUmpmeM4cB0WkOaRTXxdNS";
                string output = $"Crime Breakdown for {stateName}:\n";


                int delayedBy = 3;

                DateTime toDate = DateTime.Now.AddMonths(-delayedBy);
                DateTime fromDate = toDate.AddMonths(-1);

                string from = $"{fromDate:MM-yyyy}";
                string to = $"{toDate:MM-yyyy}";

                async Task<int> SummarizedCount(string offense)
                {
                    string url = "";

                    string off = offense;
                    if (off == "100")
                    {
                        url = $"https://api.usa.gov/crime/fbi/cde/nibrs/state/{state}/{offense}?type=counts&from={from}&to={to}&API_KEY={fbiKey}";
                    }
                    else
                    {
                        url = $"https://api.usa.gov/crime/fbi/cde/summarized/state/{state}/{offense}?type=counts&from={from}&to={to}&API_KEY={fbiKey}";
                    }

                    string response = await client.GetStringAsync(url);
                    JObject obj = JObject.Parse(response);

                    JToken data = obj["offenses"]?["actuals"]?[$"{stateName} Offenses"];
                    int total = 0;
                    if (data != null)
                    {
                        foreach (var month in data.Children<JProperty>())
                        {
                            if (month.Value.Type != JTokenType.Null)
                                total += month.Value.Value<int>();
                        }
                    }

                    return total;
                }


                async Task<string> PopulationCount()
                {
                    string url = $"https://api.usa.gov/crime/fbi/cde/nibrs/state/{state}/HOM?type=counts&from={from}&to={to}&API_KEY={fbiKey}";
                    string response = await client.GetStringAsync(url);
                    JObject obj = JObject.Parse(response);

                    string data = obj["populations"]?["population"]?[stateName]?[to].ToString();
                    return data;
                }

                int numAssaults = await SummarizedCount("ASS");
                output += $"Number of Aggravated Assaults Reported this Month: {numAssaults}\n";

                int numHomicides = await SummarizedCount("HOM");
                output += $"Number of Homicides Reported this Month: {numHomicides}\n";

                int numKidnappings = await SummarizedCount("100"); // 100 = kidnapping/abduction enum
                output += $"Number of Abductions or Kidnappings Reported this Month: {numKidnappings}\n";

                int numRobberies = await SummarizedCount("ROB");
                int numBurglaries = await SummarizedCount("BUR");
                output += $"Number of Robberies and Burglaries Reported this Month: {numRobberies + numBurglaries}\n";

                int numSexualAssaults = await SummarizedCount("RPE");
                output += $"Number of Sexual Assaults Reported this Month: {numSexualAssaults}\n\n";

                string populationOfState = await PopulationCount();
                output += $"Population of {stateName}: {populationOfState}\n";

                double crimeIndex = (numAssaults + numHomicides + numRobberies + numBurglaries + numSexualAssaults)
                                    / Convert.ToDouble(populationOfState) * 100000;
                crimeIndex = Math.Round(crimeIndex, 2);

                string lesserOrGreater;
                if (crimeIndex < 30)
                {
                    lesserOrGreater = "less";
                }
                else
                {
                    lesserOrGreater = "greater";
                }
                output += $"Monthly Violent Crime Rate per 100,000 People: {crimeIndex} \n (this is {lesserOrGreater} than the national average)";

                return output.Replace("\n", "<br/>");
            }
            catch (Exception ex)
            {
                return ex.Message;
            }

        }
    }
}
