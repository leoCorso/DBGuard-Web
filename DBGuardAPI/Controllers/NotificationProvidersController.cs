using System.Reflection.Metadata.Ecma335;
using DBGuardAPI.Data.DTOs.NotificationProviderDTOs;
using DBGuardAPI.Data.DTOs.RequestResponseDTOs;
using DBGuardAPI.Data.Enums;
using DBGuardAPI.Data.Models;
using DBGuardAPI.Data.Models.NotificationProviders;
using DBGuardAPI.Data.Models.ServiceProviders;
using DBGuardAPI.Data.StaticData;
using DBGuardAPI.Helpers;
using DBGuardAPI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sieve.Models;

namespace DBGuardAPI.Controllers
{
    /// <summary>
    /// Api controller for notification providers
    /// </summary>
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class NotificationProvidersController: ControllerBase
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly CredentialProtector _credentialProtector;
        private readonly UserManager<User> _userManager;
        private readonly ILogger<NotificationProvidersController> _logger;
        private readonly EntityViewGetter _entityViewGetter;
        private readonly INotificationService _notificationService;
        public NotificationProvidersController(ApplicationDbContext dbContext, CredentialProtector credentialProtector, ILogger<NotificationProvidersController> logger, UserManager<User> userManager, EntityViewGetter entityViewGetter, INotificationService notificationService)
        {
            _dbContext = dbContext;
            _credentialProtector = credentialProtector;
            _logger = logger;
            _userManager = userManager;
            _entityViewGetter = entityViewGetter;
            _notificationService = notificationService;
        }
        /// <summary>
        /// Gets a notification providers details.
        /// </summary>
        /// <param name="id">The id of the notification provider to get.</param>
        /// <returns>The notification provider.</returns>
        /// <exception cref="NotSupportedException">Thrown when the notification provider cannot be pattern matched with a supported NotificationProvider.</exception>
        [ProducesResponseType<NotificationProviderDTO>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [HttpGet(nameof(GetNotificationProviderDetail))]
        public async Task<ActionResult<NotificationProviderDTO>> GetNotificationProviderDetail([FromQuery] int id, CancellationToken ct)
        {

            NotificationProvider? provider = await _dbContext.NotificationProviders
                .AsNoTracking()
                .Where(provider => provider.Id == id)
                .Include(provider => provider.CreatedByUser)
                .FirstOrDefaultAsync(ct);
            User user = (await _userManager.GetUserAsync(User))!;
            if(provider is null)
            {
                _logger.LogWarning("A notification provider detail request was made for a non-existing id {ProviderId}", id);
                return NotFound(new { Message = $"No notification provider was found for {id}" });
            }
            return provider switch
            {
                EmailProvider email => new EmailProviderDTO
                {
                    Id = email.Id,
                    NotificationType = email.ProviderType,
                    CreateDate = email.CreateDate,
                    LastEdited = email.LastEditedDate,
                    CreatedByUserId = email.CreatedByUserId,
                    CreatedByUsername = email.CreatedByUser?.UserName,
                    SMTPServer = email.SMTPServer,
                    Username = email.Username,
                    Port = email.Port,
                    Password = await _userManager.IsInRoleAsync(user, RoleNames.Admin) ? _credentialProtector.Decrypt(email.Password) : null,
                    SenderEmail = email.SenderEmail
                },
                HTTPProvider http => new HTTPProviderDTO
                {
                    Id = http.Id,
                    NotificationType = http.ProviderType,
                    CreateDate = http.CreateDate,
                    LastEdited = http.LastEditedDate,
                    CreatedByUserId = http.CreatedByUserId,
                    CreatedByUsername = http.CreatedByUser?.UserName!
                },
                _ => throw new NotSupportedException($"The notification provider {provider} is not supported")
            };
        }
        /// <summary>
        /// Filters, sorts and paginates notification provider records.
        /// </summary>
        /// <remarks>Returns a bad request when the <see cref="SieveModel.PageSize"/> or <see cref="SieveModel.Page"/> are missing as its requried for pagination.</remarks>
        /// <param name="sieveParams">The query params to filter, sort and paginate.</param>
        /// <returns>The filtered, paginated and sorted records of notification providers and total items, total pages, current page, and page size.</returns>
        [ProducesResponseType<PagedResponseDTO<NotificationProviderDTO>>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [HttpGet(nameof(GetNotificationProviders))]
        public async Task<ActionResult<PagedResponseDTO<NotificationProviderDTO>>> GetNotificationProviders([FromQuery] SieveModel sieveParams, CancellationToken ct)
        {
            if(sieveParams.Page is null || sieveParams.PageSize is null)
            {
                return BadRequest();
            }

            IQueryable<NotificationProviderDTO> query = _dbContext.NotificationProviders.AsNoTracking()
                .Include(provider => provider.CreatedByUser)
                .Select(provider => new NotificationProviderDTO
                {
                    Id = provider.Id,
                    NotificationType = provider.ProviderType,
                    CreateDate = provider.CreateDate,
                    LastEdited = provider.LastEditedDate,
                    CreatedByUserId = provider.CreatedByUserId,
                    CreatedByUsername = provider.CreatedByUser!.UserName!
                }).AsQueryable();
            return await _entityViewGetter.GetPagedResponseAsync(sieveParams, query, ct);
        }
        /// <summary>
        /// Gets a notification provider to edit.
        /// </summary>
        /// <remarks>Returns a conflict if the provider to edit is a system generated provider.</remarks>
        /// <param name="providerId">The id of the provider to edit.</param>
        /// <returns>The notification provider to edit.</returns>
        /// <exception cref="InvalidOperationException">Thrown when the provider pattern does not match an existing provider type.</exception>
        [ProducesResponseType<CreateNotificationProviderDTO>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        [HttpGet(nameof(GetProviderToEdit))]
        [Authorize(Roles = RoleNames.Admin)]
        public async Task<ActionResult<CreateNotificationProviderDTO>> GetProviderToEdit([FromQuery] int providerId, CancellationToken ct)
        {
            NotificationProvider? provider = await _dbContext.NotificationProviders.FindAsync(providerId, ct);
            if(provider is null)
            {
                _logger.LogWarning("A get provider to edit request was made on an invalid provider id {ProviderId}", providerId);
                return NotFound();
            }
            if(provider.ProviderType == NotificationType.HTTP)
            {
                return Conflict(new { Message = "System made providers cannot be edited"});
            }
            return provider switch
            {
                EmailProvider email => new CreateEmailNotificationProviderDTO
                {
                    Id = email.Id,
                    ProviderType = email.ProviderType,
                    SMTPServer = email.SMTPServer,
                    Port = email.Port,
                    Username = email.Username,
                    Password = _credentialProtector.Decrypt(email.Password),
                    SenderEmail = email.SenderEmail
                },
            _ => throw new InvalidOperationException()
            };
        }

        /// <summary>
        /// Adds a new notification provider.
        /// </summary>
        /// <remarks>If the <see cref="CreateNotificationProviderDTO.VerifyProvider"/> is true, it will attempt to test the provider.</remarks>
        /// <param name="newProvider">The new provider to create.</param>
        /// <returns>The created notification provider.</returns>
        [ProducesResponseType<NotificationProviderDTO>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status502BadGateway)]
        [Authorize(Roles = RoleNames.Admin)]
        [HttpPost(nameof(PostNotificationProvider))]
        public async Task<ActionResult<NotificationProviderDTO>> PostNotificationProvider(CreateNotificationProviderDTO newProvider, CancellationToken ct)
        {
            User user = (await _userManager.GetUserAsync(User))!;
            NotificationProvider provider;
            if (newProvider.VerifyProvider)
            {
                try
                {
                    switch (newProvider)
                    {
                        case CreateEmailNotificationProviderDTO emailNotificationProviderDTO:
                            await _notificationService.TestEmailProviderAsync(emailNotificationProviderDTO.SMTPServer, emailNotificationProviderDTO.Port, emailNotificationProviderDTO.Username, emailNotificationProviderDTO.Password, ct);
                            break;
                    }
                }
                catch (Exception ex)
                {
                    return StatusCode(StatusCodes.Status502BadGateway, new { ex.Message });

                }
            }
            switch(newProvider)
            {
                case CreateEmailNotificationProviderDTO emailNotificationProviderDTO:
                    if(string.IsNullOrWhiteSpace(emailNotificationProviderDTO.SMTPServer) || string.IsNullOrWhiteSpace(emailNotificationProviderDTO.Username) || string.IsNullOrWhiteSpace(emailNotificationProviderDTO.Password) || string.IsNullOrWhiteSpace(emailNotificationProviderDTO.SenderEmail))
                    {
                        return BadRequest();
                    }
                    provider = new EmailProvider
                    {
                        SMTPServer = emailNotificationProviderDTO.SMTPServer.Trim(),
                        Port = emailNotificationProviderDTO.Port,
                        Username = emailNotificationProviderDTO.Username.Trim(),
                        Password = _credentialProtector.Encrypt(emailNotificationProviderDTO.Password),
                        SenderEmail = emailNotificationProviderDTO.SenderEmail.Trim(),
                        CreatedByUserId = user.Id
                    };
                    break;
                default:
                    return BadRequest(new { Message = $"Provider of type {newProvider.ProviderType} is not supported" });
            }
            await _dbContext.AddAsync(provider);
            await _dbContext.SaveChangesAsync(ct);
            _logger.LogInformation("A notification provider was created {ProviderId}", newProvider.Id);
            NotificationProvider providerToReturn = (await _dbContext.NotificationProviders.AsNoTracking().Where(existingProvider => provider.Id == existingProvider.Id).Include(existingProvider => existingProvider.CreatedByUser).FirstOrDefaultAsync(ct))!;
            return NotificationProviderHelper.MapToDTO(providerToReturn); // We dont return the CreatedAction object since it was not working with Json mapping.
        }

        /// <summary>
        /// Tests a provider.
        /// </summary>
        /// <param name="providerId">The id of the provider to test.</param>
        /// <returns>A status code of the test result.</returns>
        [ProducesResponseType<ActionResult>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status502BadGateway)]
        [HttpPost(nameof(TestNotificationProvider))]
        public async  Task<ActionResult> TestNotificationProvider([FromQuery] int providerId, CancellationToken ct)
        {
            NotificationProvider? provider = await _dbContext.NotificationProviders
                .Where(provider => provider.Id == providerId)
                .FirstOrDefaultAsync(ct);
            if(provider is null)
            {
                _logger.LogError("A provider test was attempted on a non-existing provider id {ProviderId}", providerId);
                return NotFound();
            }
            try
            {
                switch (provider)
                {
                    case EmailProvider emailProvider:
                        string password = _credentialProtector.Decrypt(emailProvider.Password);
                        await _notificationService.TestEmailProviderAsync(emailProvider.SMTPServer, emailProvider.Port, emailProvider.Username, password, ct);
                        break;
                }
                return Ok();
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status502BadGateway, new {  ex.Message });
            }
        }

        /// <summary>
        /// Updates a notification provider.
        /// </summary>
        /// <remarks>
        /// Checks that <see cref="CreateNotificationProviderDTO.Id"/> is not null since the type is also used to create new providers.
        /// If <see cref="CreateNotificationProviderDTO.VerifyProvider"/> is true, it will test the provider before updating.
        /// </remarks>
        /// <param name="updatedProvider">The updated provider to edit.</param>
        /// <returns>The updated provider.</returns>
        [ProducesResponseType<NotificationProviderDTO>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        [ProducesResponseType(StatusCodes.Status502BadGateway)]
        [Authorize(Roles = RoleNames.Admin)]
        [HttpPut(nameof(PutNotificationProvider))]
        public async Task<ActionResult<NotificationProviderDTO>> PutNotificationProvider(CreateNotificationProviderDTO updatedProvider, CancellationToken ct)
        {
            if(updatedProvider.Id is null)
            {
                _logger.LogError("A notification provider edit was attempted without providing a provider id");
                return BadRequest();
            }
            NotificationProvider? providerToEdit = await _dbContext.NotificationProviders.FindAsync(updatedProvider.Id, ct);
            if(providerToEdit is null)
            {
                _logger.LogWarning("A notification provider edit was attempted with an invalid provider id {ProviderId}", updatedProvider.Id);
                return NotFound();
            }
            if(GuardNotificationHelper.SystemNotificationTypes.Contains(updatedProvider.ProviderType))
            {
                return Conflict(new { Message = "System made providers cannot be edited" });
            }
            if (updatedProvider.VerifyProvider)
            {
                try
                {
                    switch (updatedProvider)
                    {
                        case CreateEmailNotificationProviderDTO emailProvider:
                            await _notificationService.TestEmailProviderAsync(emailProvider.SMTPServer, emailProvider.Port, emailProvider.Username, emailProvider.Password, ct);
                            break;
                    }
                }
                catch (Exception ex)
                {
                    return StatusCode(StatusCodes.Status502BadGateway, new { ex.Message });
                }
            }
            switch (providerToEdit)
            {
                case EmailProvider emailProvider when updatedProvider is CreateEmailNotificationProviderDTO emailUpdatedProvider:
                    if (string.IsNullOrWhiteSpace(emailProvider.SMTPServer) || string.IsNullOrWhiteSpace(emailProvider.Username) || string.IsNullOrWhiteSpace(emailProvider.Password) || string.IsNullOrWhiteSpace(emailProvider.SenderEmail))
                    {
                        return BadRequest();
                    }
                    emailProvider.SMTPServer = emailUpdatedProvider.SMTPServer.Trim();
                    emailProvider.Port = emailUpdatedProvider.Port;
                    emailProvider.Username = emailUpdatedProvider.Username.Trim();
                    emailProvider.SenderEmail = emailUpdatedProvider.SenderEmail.Trim();
                    emailProvider.Password = _credentialProtector.Encrypt(emailUpdatedProvider.Password);
                    break;
                default:
                    _logger.LogError("A provider was edited with an invalid provider type {Type}", updatedProvider.ProviderType);
                    return BadRequest();
            }

            await _dbContext.SaveChangesAsync(ct);
            _logger.LogInformation("A notification provider was edited {ProviderId}", updatedProvider.Id);
            NotificationProvider providerDTO = (await _dbContext.NotificationProviders.Where(provider => provider.Id == updatedProvider.Id).Include(provider => provider.CreatedByUser).FirstOrDefaultAsync(ct))!;
            return NotificationProviderHelper.MapToDTO(providerDTO);
        }

        /// <summary>
        /// Deletes a notification provider.
        /// </summary>
        /// <remarks>
        /// Returns a conflict if there are guard notifications using this provider.
        /// Returns a conflict if the provider to delete is a system generated provider.
        /// </remarks>
        /// <param name="providerId">The id of the notification provider to delete.</param>
        /// <returns>A status result of the deletion.</returns>
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        [HttpDelete(nameof(DeleteProvider))]
        [Authorize(Roles = RoleNames.Admin)]
        public async Task<ActionResult> DeleteProvider([FromQuery] int providerId, CancellationToken ct)
        {
            // Ensure provider exists
            NotificationProvider? providerToDel = await _dbContext.NotificationProviders.FindAsync(providerId, ct);
            if(providerToDel is null)
            {
                _logger.LogError("A provider deleting was attempted on a non-existing provider {ProviderId}", providerId);
                return NotFound();
            }
            if(GuardNotificationHelper.SystemNotificationTypes.Contains(providerToDel.ProviderType))
            {
                return Conflict(new { Message = "System made providers cannot be deleted"});
            }
            // Ensure no notifications are using this provider
            if(await _dbContext.GuardNotifications.AnyAsync(notification => notification.NotificationProviderId == providerId, ct))
            {
                return Conflict(new { Message = "There are guards using this provider. Please first update or delete those notifications" });
            }
            _dbContext.NotificationProviders.Remove(providerToDel);
            await _dbContext.SaveChangesAsync(ct);
            _logger.LogInformation("A notification provider was deleted {ProviderId}", providerId);
            return NoContent();
        }
    }
}
