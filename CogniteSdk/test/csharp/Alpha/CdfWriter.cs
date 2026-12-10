// Copyright 2026 Cognite AS
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using CogniteSdk;
using CogniteSdk.Alpha;
using Xunit;

namespace Test.CSharp.Alpha
{
    public class CdfWriterTests
    {
        // The SDK's own serializer options, so the tests check the same wire format the client sends.
        private static readonly JsonSerializerOptions _jsonOptions = Oryx.Cognite.Common.jsonOptions;

        [Fact]
        public void TestSetupRequestSerialization()
        {
            var mapping = new CdfWriterMapping
            {
                ExternalId = "fba8cb22-e44a-4ee1-9282-57ce84f23d7c",
                Name = "Norway",
                Kind = "spaceRouting",
            };
            mapping.AddResource("CogniteTimeseries", new CdfWriterMappingResource
            {
                Parameters = new CdfWriterSpaceRoutingParameters
                {
                    Property = new[] { "externalId" },
                    Rules = new[] { new CdfWriterSpaceRoutingRule { Pattern = "nor-.*", Space = "sp-norway" } },
                    Default = "sp-other",
                },
                Properties = "input",
                AutoCreateDirectRelations = false,
            });
            mapping.AddResource("CogniteSourceSystem", new CdfWriterMappingResource
            {
                Parameters = new CdfWriterSpaceRoutingParameters { Default = "sp-norway" },
            });

            var request = new CdfWriterSetupRequest
            {
                IntegrationId = "my-integration",
                ExtractorType = "cognite-opcua",
                ExtractorVersion = "1.0.0",
                Merge = "preserve",
                Mappings = new[] { mapping },
                Bindings = new[]
                {
                    new CdfWriterBinding { TaskGroupId = "timeseries-write-path", MappingId = "fba8cb22-e44a-4ee1-9282-57ce84f23d7c" },
                    new CdfWriterBinding { TaskId = "Browse DB Hierarchy", MappingId = "c41f6d0e-93a2-4b7c-8e15-2f6a0b9d7c38" },
                    new CdfWriterBinding { TaskId = "Stream DB data to CDF", MappingId = "c41f6d0e-93a2-4b7c-8e15-2f6a0b9d7c38" },
                },
            };

            var json = JsonSerializer.Serialize(request, _jsonOptions);
            var expected = JsonNode.Parse("""
                {
                    "integrationId": "my-integration",
                    "extractorType": "cognite-opcua",
                    "extractorVersion": "1.0.0",
                    "merge": "preserve",
                    "mappings": [{
                        "externalId": "fba8cb22-e44a-4ee1-9282-57ce84f23d7c",
                        "name": "Norway",
                        "kind": "spaceRouting",
                        "resources": {
                            "CogniteTimeseries": {
                                "parameters": {
                                    "property": ["externalId"],
                                    "rules": [{ "pattern": "nor-.*", "space": "sp-norway" }],
                                    "default": "sp-other"
                                },
                                "properties": "input",
                                "autoCreateDirectRelations": false
                            },
                            "CogniteSourceSystem": {
                                "parameters": { "default": "sp-norway" }
                            }
                        }
                    }],
                    "bindings": [
                        { "taskGroupId": "timeseries-write-path", "mappingId": "fba8cb22-e44a-4ee1-9282-57ce84f23d7c" },
                        { "taskId": "Browse DB Hierarchy", "mappingId": "c41f6d0e-93a2-4b7c-8e15-2f6a0b9d7c38" },
                        { "taskId": "Stream DB data to CDF", "mappingId": "c41f6d0e-93a2-4b7c-8e15-2f6a0b9d7c38" }
                    ]
                }
                """);
            Assert.True(JsonNode.DeepEquals(expected, JsonNode.Parse(json)), json);
        }

        [Fact]
        public void TestPayloadRequestSerialization()
        {
            var task = new CdfWriterTaskData { TaskId = "Stream data to CDF" };
            task.AddResource("CogniteTimeseries", new CdfWriterResourceOperations
            {
                Upsert = new[]
                {
                    new CdfWriterUpsertItem
                    {
                        ExternalId = "ts1",
                        Type = "ts-type",
                        Properties = new Dictionary<string, object> { ["type"] = "numeric", ["name"] = "TS 1" },
                    },
                },
                Datapoints = new[]
                {
                    new CdfWriterDatapointsItem
                    {
                        ExternalId = "ts1",
                        Type = "numeric",
                        Datapoints = new[]
                        {
                            new CdfWriterDatapoint { Timestamp = 1000, Value = MultiValue.Create(1.5) },
                            new CdfWriterDatapoint { Timestamp = 2000, Status = StatusCode.Create(0x80000000) },
                        },
                    },
                    new CdfWriterDatapointsItem
                    {
                        ExternalId = "ts2",
                        Type = "state",
                        Datapoints = new[]
                        {
                            new CdfWriterDatapoint { Timestamp = 1000, Value = MultiValue.Create(3L), StringValue = "" },
                        },
                    },
                },
            });
            task.AddResource("edges", new CdfWriterResourceOperations
            {
                Delete = new[] { new CdfWriterDeleteItem { ExternalId = "e1", InstanceType = "edge" } },
            });

            var request = new CdfWriterPayloadRequest
            {
                IntegrationId = "my-integration",
                Version = 7,
                Data = new[] { task },
            };

            var json = JsonSerializer.Serialize(request, _jsonOptions);
            var expected = JsonNode.Parse("""
                {
                    "integrationId": "my-integration",
                    "version": 7,
                    "data": [{
                        "taskId": "Stream data to CDF",
                        "resources": {
                            "CogniteTimeseries": {
                                "upsert": [{ "externalId": "ts1", "type": "ts-type", "properties": { "type": "numeric", "name": "TS 1" } }],
                                "datapoints": [
                                    {
                                        "externalId": "ts1",
                                        "type": "numeric",
                                        "datapoints": [
                                            { "timestamp": 1000, "value": 1.5 },
                                            { "timestamp": 2000, "value": null, "status": { "code": 2147483648 } }
                                        ]
                                    },
                                    {
                                        "externalId": "ts2",
                                        "type": "state",
                                        "datapoints": [{ "timestamp": 1000, "value": 3, "stringValue": "" }]
                                    }
                                ]
                            },
                            "edges": {
                                "delete": [{ "externalId": "e1", "instanceType": "edge" }]
                            }
                        }
                    }]
                }
                """);
            Assert.True(JsonNode.DeepEquals(expected, JsonNode.Parse(json)), json);
        }

        [Theory]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        public void TestNonFiniteDoubleIsSerializedAsNull(double value)
        {
            var item = new CdfWriterDatapoint { Timestamp = 1000, Value = MultiValue.Create(value) };
            var json = JsonSerializer.Serialize(item, _jsonOptions);
            var node = JsonNode.Parse(json)!.AsObject();
            Assert.Null(node["value"]);
        }

        [Fact]
        public void TestObjectDictionaryWritesNestedValues()
        {
            var properties = new Dictionary<string, object>
            {
                ["type"] = "numeric",
                ["count"] = 2,
                ["nested"] = new Dictionary<string, object> { ["enabled"] = true },
                ["missing"] = null,
            };

            var json = JsonSerializer.Serialize(properties, _jsonOptions);
            var expected = JsonNode.Parse("""
                { "type": "numeric", "count": 2, "nested": { "enabled": true }, "missing": null }
                """);
            Assert.True(JsonNode.DeepEquals(expected, JsonNode.Parse(json)), json);
        }

        [Fact]
        public void TestPayloadResponseDeserialization()
        {
            var response = JsonSerializer.Deserialize<CdfWriterPayloadResponse>("""
                {
                    "data": [{
                        "taskId": "Stream data to CDF",
                        "resources": {
                            "CogniteTimeseries": {
                                "upsert": {
                                    "mappingId": "m1",
                                    "status": 200,
                                    "body": { "items": [] },
                                    "created": 1,
                                    "updated": 0,
                                    "typeMismatches": [{ "itemIndex": 0, "space": "sp", "externalId": "ts1", "requestedType": "state", "storedType": "numeric" }],
                                    "placementConflicts": [{ "itemIndex": 0, "externalId": "ts1", "recordedSpace": "a", "evaluatedSpace": "b" }],
                                    "mismatched": [{ "space": "sp", "externalId": "ts1", "property": "type", "sent": "state", "found": "numeric" }]
                                },
                                "datapoints": { "mappingId": "m1", "status": null, "body": null }
                            }
                        }
                    }]
                }
                """, _jsonOptions);

            var task = Assert.Single(response.Data);
            Assert.Equal("Stream data to CDF", task.TaskId);
            var upsert = task.Resources["CogniteTimeseries"]["upsert"];
            Assert.Equal("m1", upsert.MappingId);
            Assert.Equal(200, upsert.Status);
            Assert.Equal(JsonValueKind.Object, upsert.Body.Value.ValueKind);
            Assert.Equal(1, upsert.Created);
            Assert.Null(upsert.Skipped);
            Assert.Equal("numeric", Assert.Single(upsert.TypeMismatches).StoredType);
            Assert.Equal("a", Assert.Single(upsert.PlacementConflicts).RecordedSpace);
            Assert.Equal("numeric", Assert.Single(upsert.Mismatched).Found.Value.GetString());
            var datapoints = task.Resources["CogniteTimeseries"]["datapoints"];
            Assert.Null(datapoints.Status);
            Assert.True(datapoints.Body is null || datapoints.Body.Value.ValueKind == JsonValueKind.Null);
        }

        [Fact]
        public async Task TestPayloadMultiStatusReturnsPerOperationResults()
        {
            // The CDF writer answers 207 when some CDF calls fail. That is a success for the client, and the
            // per-operation results are in the body.
            var handler = new StubHandler(HttpStatusCode.MultiStatus, """
                {
                    "data": [{
                        "taskId": "Stream data to CDF",
                        "resources": {
                            "CogniteTimeseries": {
                                "upsert": { "mappingId": "m1", "status": 200, "body": { "items": [] } },
                                "datapoints": { "mappingId": "m1", "status": 500, "body": null }
                            }
                        }
                    }]
                }
                """);
            using var httpClient = new HttpClient(handler);
            var client = Client.Builder.Create(httpClient)
                .SetAppId("test")
                .SetProject("project")
                .SetTokenProvider(_ => Task.FromResult("token"))
                .Build();

            var response = await client.Alpha.CdfWriter.PayloadAsync(new CdfWriterPayloadRequest { IntegrationId = "my-integration" });

            var task = Assert.Single(response.Data);
            Assert.Equal("Stream data to CDF", task.TaskId);
            Assert.Equal(200, task.Resources["CogniteTimeseries"]["upsert"].Status);
            Assert.Equal(500, task.Resources["CogniteTimeseries"]["datapoints"].Status);
        }

        [Fact]
        public async Task TestPayloadRejectsNullRequest()
        {
            using var httpClient = new HttpClient();
            var client = Client.Builder.Create(httpClient)
                .SetAppId("test")
                .SetProject("project")
                .SetTokenProvider(_ => Task.FromResult("token"))
                .Build();

            await Assert.ThrowsAsync<ArgumentNullException>(() => client.Alpha.CdfWriter.PayloadAsync(null));
        }

        [Fact]
        public async Task TestSetupRejectsNullRequest()
        {
            using var httpClient = new HttpClient();
            var client = Client.Builder.Create(httpClient)
                .SetAppId("test")
                .SetProject("project")
                .SetTokenProvider(_ => Task.FromResult("token"))
                .Build();

            await Assert.ThrowsAsync<ArgumentNullException>(() => client.Alpha.CdfWriter.SetupAsync(null));
        }

        [Fact]
        public async Task TestValidationErrorDetailsAndRequestIdAreKept()
        {
            // The CDF writer reports a 422 as { error: { code, message, errors: [{ path, reason }] } }, where
            // errors is not a standard CDF error member. The request id arrives in lower case, as over HTTP/2.
            var handler = new StubHandler(HttpStatusCode.UnprocessableEntity, """
                {
                    "error": {
                        "code": 422,
                        "message": "setup validation failed",
                        "errors": [
                            { "path": "bindings[0]", "reason": "binding names no task group" },
                            { "path": "mappings[0].resources.CogniteTimeseries", "reason": "missing default" }
                        ]
                    }
                }
                """, ("x-request-id", "req-123"));
            using var httpClient = new HttpClient(handler);
            var client = Client.Builder.Create(httpClient)
                .SetAppId("test")
                .SetProject("project")
                .SetTokenProvider(_ => Task.FromResult("token"))
                .Build();

            var ex = await Assert.ThrowsAsync<ResponseException>(() =>
                client.Alpha.CdfWriter.SetupAsync(new CdfWriterSetupRequest { IntegrationId = "my-integration" }));

            Assert.Equal(422, ex.Code);
            Assert.Equal("setup validation failed", ex.Message);
            Assert.Equal("req-123", ex.RequestId);
            var errors = ex.AdditionalData["errors"];
            Assert.Equal(2, errors.GetArrayLength());
            Assert.Equal("bindings[0]", errors[0].GetProperty("path").GetString());
            Assert.Equal("missing default", errors[1].GetProperty("reason").GetString());
        }

        private sealed class StubHandler : HttpMessageHandler
        {
            private readonly HttpStatusCode _status;
            private readonly string _body;
            private readonly (string Name, string Value)? _header;

            public StubHandler(HttpStatusCode status, string body, (string, string)? header = null)
            {
                _status = status;
                _body = body;
                _header = header;
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                var response = new HttpResponseMessage(_status)
                {
                    Content = new StringContent(_body, Encoding.UTF8, "application/json"),
                };
                if (_header is { } header) response.Headers.TryAddWithoutValidation(header.Name, header.Value);
                return Task.FromResult(response);
            }
        }

        [Fact]
        public void TestAddMethodsRejectNullArguments()
        {
            var mapping = new CdfWriterMapping();
            var resource = Assert.Throws<ArgumentNullException>(() => mapping.AddResource(null!, new CdfWriterMappingResource()));
            Assert.Equal("resource", resource.ParamName);
            var config = Assert.Throws<ArgumentNullException>(() => mapping.AddResource("CogniteTimeseries", null!));
            Assert.Equal("config", config.ParamName);

            var task = new CdfWriterTaskData();
            var taskResource = Assert.Throws<ArgumentNullException>(() => task.AddResource(null!, new CdfWriterResourceOperations()));
            Assert.Equal("resource", taskResource.ParamName);
            var operations = Assert.Throws<ArgumentNullException>(() => task.AddResource("edges", null!));
            Assert.Equal("operations", operations.ParamName);

            // Failed calls must not create the collections.
            Assert.Null(mapping.Resources);
            Assert.Null(task.Resources);
        }

        [Fact]
        public void TestAddMethodsCreateCollectionsOnFirstUse()
        {
            var mapping = new CdfWriterMapping();
            Assert.Null(mapping.Resources);
            mapping.AddResource("CogniteTimeseries", new CdfWriterMappingResource { Properties = "input" });
            Assert.Equal("input", mapping.Resources!["CogniteTimeseries"].Properties);

            var task = new CdfWriterTaskData();
            Assert.Null(task.Resources);
            task.AddResource("edges", new CdfWriterResourceOperations());
            Assert.Single(task.Resources!);
        }

        [Fact]
        public void TestConstructorsCopyDictionaries()
        {
            var resources = new Dictionary<string, CdfWriterMappingResource> { ["CogniteTimeseries"] = new CdfWriterMappingResource() };
            var mapping = new CdfWriterMapping(resources);
            resources.Clear();
            Assert.Single(mapping.Resources!);

            var operations = new Dictionary<string, CdfWriterResourceOperations> { ["edges"] = new CdfWriterResourceOperations() };
            var task = new CdfWriterTaskData(operations);
            operations.Clear();
            Assert.Single(task.Resources!);
        }

        [Fact]
        public void TestUnsetCollectionsAreOmittedFromJson()
        {
            var setup = JsonNode.Parse(JsonSerializer.Serialize(new CdfWriterSetupRequest { IntegrationId = "my-integration" }, _jsonOptions))!.AsObject();
            Assert.False(setup.ContainsKey("mappings"));
            Assert.False(setup.ContainsKey("bindings"));

            var mapping = JsonNode.Parse(JsonSerializer.Serialize(new CdfWriterMapping { ExternalId = "m" }, _jsonOptions))!.AsObject();
            Assert.False(mapping.ContainsKey("resources"));

            var task = JsonNode.Parse(JsonSerializer.Serialize(new CdfWriterTaskData { TaskId = "t" }, _jsonOptions))!.AsObject();
            Assert.False(task.ContainsKey("resources"));
        }
    }
}
