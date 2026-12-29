using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Extensions.Logging;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;
using MdExplorer.Features.Configuration.Interfaces;
using MdExplorer.Features.Configuration.Models;

namespace MdExplorer.Features.Configuration.Services
{
    public class ApplicationExtensionConfigurationService : IApplicationExtensionConfiguration
    {
        private readonly ILogger<ApplicationExtensionConfigurationService> _logger;
        private ApplicationExtensionConfigurationModel _configuration;
        private string _projectPath;
        private string _configFilePath;

        public ApplicationExtensionConfigurationService(
            ILogger<ApplicationExtensionConfigurationService> logger)
        {
            _logger = logger;
            // Load default configuration initially
            // Configuration will be reloaded when project path is set
            LoadDefaultConfiguration();
        }

        /// <summary>
        /// Sets the current project path and reloads configuration.
        /// Called when a project is opened.
        /// </summary>
        public void SetProjectPath(string projectPath)
        {
            if (string.IsNullOrEmpty(projectPath) || !Directory.Exists(projectPath))
            {
                _logger.LogWarning($"Invalid project path provided: {projectPath}");
                return;
            }

            _projectPath = projectPath;
            _configFilePath = Path.Combine(_projectPath, ".mdapplicationtoopen");
            LoadConfiguration();
        }

        public List<string> GetSupportedExtensions()
        {
            var extensions = _configuration.SupportedExtensions ?? new List<string>();
            // Un foglio grande di un Excel convertito sta in un CSV: chi apre gli Excel con il loro programma ci apre anche quello,
            // pure nei progetti nati prima, che nel file .mdapplicationtoopen il csv non ce l'hanno.
            return extensions.Contains("xlsx", StringComparer.OrdinalIgnoreCase) && !extensions.Contains("csv", StringComparer.OrdinalIgnoreCase)
                ? extensions.Append("csv").ToList()
                : extensions;
        }

        public bool IsExtensionSupported(string extension)
        {
            if (string.IsNullOrEmpty(extension))
                return false;

            // Remove dot if present
            extension = extension.TrimStart('.');
            
            return GetSupportedExtensions().Contains(extension, StringComparer.OrdinalIgnoreCase);
        }

        public void ReloadConfiguration()
        {
            LoadConfiguration();
        }

        private void LoadConfiguration()
        {
            // If no project path set yet, use defaults
            if (string.IsNullOrEmpty(_configFilePath))
            {
                LoadDefaultConfiguration();
                return;
            }

            if (File.Exists(_configFilePath))
            {
                try
                {
                    var yamlContent = File.ReadAllText(_configFilePath);
                    var deserializer = new DeserializerBuilder()
                        .WithNamingConvention(CamelCaseNamingConvention.Instance)
                        .Build();

                    _configuration = deserializer.Deserialize<ApplicationExtensionConfigurationModel>(yamlContent);
                    _logger.LogInformation($"Loaded application extension configuration from {_configFilePath} with {_configuration.SupportedExtensions?.Count ?? 0} extensions");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to load .mdapplicationtoopen configuration. Using default values.");
                    LoadDefaultConfiguration();
                }
            }
            else
            {
                _logger.LogWarning($".mdapplicationtoopen file not found at {_configFilePath}. Using default values.");
                LoadDefaultConfiguration();
            }
        }

        private void LoadDefaultConfiguration()
        {
            _configuration = new ApplicationExtensionConfigurationModel
            {
                SupportedExtensions = new List<string> { "xlsx", "pdf", "bmpr", "docx", "pptx", "xls", "ppt" }
            };
        }
    }
}