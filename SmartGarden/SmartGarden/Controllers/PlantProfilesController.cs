using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartGarden.Repositories;
using SmartGarden.Shared.DTOs;
using SmartGarden.Shared.Entities;

namespace SmartGarden.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class PlantProfilesController : ControllerBase
    {
        private readonly IPlantProfileRepository _plantProfileRepository;

        public PlantProfilesController(IPlantProfileRepository plantProfileRepository)
        {
            _plantProfileRepository = plantProfileRepository;
        }

        [Authorize]
        [HttpGet("lookup")]
        public async Task<IActionResult> GetPlantProfilesLookup()
        {
            var profiles = await _plantProfileRepository.GetAllPlantProfilesAsync();

            var lookup = profiles.Select(p => new PlantProfileLookupDTO
            {
                Id = p.Id,
                Name = p.Name
            }).ToList();

            return Ok(lookup);
        }

        [Authorize]
        [HttpGet("species")]
        public IActionResult GetSpecies()
        {
            return Ok(Enum.GetNames<Species>());
        }

        [Authorize]
        [HttpPost]
        public async Task<IActionResult> CreatePlantProfile([FromBody] CreatePlantProfileDTO profile)
        {
            if (!Enum.TryParse<Species>(profile.Species, true, out var species) ||
                !string.Equals(species.ToString(), profile.Species, StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError(nameof(profile.Species), "Select a valid species.");
                return ValidationProblem(ModelState);
            }

            if (profile.WateringFrequencyDays is not int wateringDays || profile.DaysToHarvest is not int harvestDays)
            {
                return BadRequest("Watering frequency and time to harvest are required.");
            }

            var plantProfile = new PlantProfile(profile.Name.Trim(), species, profile.Description ?? string.Empty, wateringDays, harvestDays);
            await _plantProfileRepository.AddPlantProfile(plantProfile);
            return Ok(new PlantProfileLookupDTO { Id = plantProfile.Id, Name = plantProfile.Name });
        }
    }
}
