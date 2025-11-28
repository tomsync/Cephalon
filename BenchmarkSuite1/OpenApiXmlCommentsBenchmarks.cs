using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using BenchmarkDotNet.Attributes;
using Microsoft.OpenApi.Models;
using Cephalon.Core.Transformers;
using Microsoft.VSDiagnostics;

namespace Cephalon.Core.Benchmarks
{
    [CPUUsageDiagnoser]
    public class OpenApiXmlCommentsBenchmarks
    {
        private string _tempXmlPath = null !;
        private string[] _xmlFiles = null !;
        private OpenApiDocument _document = null !;
        private XmlCommentsDocumentTransformer? _transformer;
        [GlobalSetup]
        public void Setup()
        {
            _tempXmlPath = Path.Combine(Path.GetTempPath(), "cephalon_test_xml_comments.xml");
            var xml = @"<?xml version=\" 1.0 \
            "?> < doc > < members > < member name =  \
            "P:MyNamespace.MyModel.temperatureC\"> < summary > Temperature  in 
            Celsius. < / summary > < remarks > -Range - 40 to 100 < / remarks > < example > 25 < / example > < / member > < / members > < / doc > "; File.WriteAllText(_tempXmlPath, xml);
            _xmlFiles = new[]
            {
                _tempXmlPath
            };
            _document = new OpenApiDocument
            {
                Components = new OpenApiComponents
                {
                    Schemas = new Dictionary<string, OpenApiSchema>
                    {
                        ["MyModel"] = new OpenApiSchema
                        {
                            Properties = new Dictionary<string, OpenApiSchema>
                            {
                                ["temperatureC"] = new OpenApiSchema()
                            }
                        }
                    }
                }
            };
            _transformer = new XmlCommentsDocumentTransformer(_xmlFiles);
        }

        [GlobalCleanup]
        public void Cleanup()
        {
            try
            {
                File.Delete(_tempXmlPath);
            }
            catch
            {
            }
        }

        [Benchmark]
        public void XmlComments_Constructor_ParseFiles()
        {
            var t = new XmlCommentsDocumentTransformer(_xmlFiles);
        }

        [Benchmark]
        public void XmlComments_Transform_Apply()
        {
            // transformer created in Setup to separate ctor cost from transform cost
            _transformer!.TransformAsync(_document, default !, CancellationToken.None).GetAwaiter().GetResult();
        }
    }
}