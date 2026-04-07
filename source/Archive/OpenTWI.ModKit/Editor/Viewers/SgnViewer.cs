using ImGuiNET;
using OpenTWI.Files;
using System;
using System.IO;
using Veldrid;

namespace OpenTWI.ModKit;

/// <summary>
/// FileTools viewer for SGN (Sign Definition) files.
/// Displays font information and sign record data.
/// </summary>
[HandlesExtension(".sgn")]
internal class SgnViewer : IFileViewer
{
	private SgnFile? _sgnFile;
	private string _fileName;
	private string _errorMessage = "";
	private int _selectedRecordIndex = 0;

	public SgnViewer(string fileName)
	{
		_fileName = fileName;
		try
		{
			using var stream = File.OpenRead(fileName);
			_sgnFile = SgnFile.Parse(stream);
		}
		catch (Exception ex)
		{
			_errorMessage = $"Failed to parse SGN: {ex.Message}";
		}
	}

	public void DrawPreview()
	{
		if (_sgnFile == null)
		{
			ImGui.TextColored(new System.Numerics.Vector4(1, 0, 0, 1), $"❌ {_errorMessage}");
			return;
		}

		// Header Information
		ImGui.Text("📋 File Header");
		ImGui.Separator();
		
		if (ImGui.BeginTable("##SgnHeader", 2, ImGuiTableFlags.Borders | ImGuiTableFlags.SizingFixedFit))
		{
			ImGui.TableNextColumn();
			ImGui.Text("Magic");
			ImGui.TableNextColumn();
			ImGui.Text($"0x{_sgnFile.Header.Magic:X2}");

			ImGui.TableNextColumn();
			ImGui.Text("Dimensions");
			ImGui.TableNextColumn();
			ImGui.Text($"{_sgnFile.Header.Width} × {_sgnFile.Header.Height}");

			ImGui.TableNextColumn();
			ImGui.Text("Font Name");
			ImGui.TableNextColumn();
			ImGui.Text(_sgnFile.Header.FontName);

			ImGui.TableNextColumn();
			ImGui.Text("Font File");
			ImGui.TableNextColumn();
			ImGui.Text(_sgnFile.Header.FontFilename);

			ImGui.TableNextColumn();
			ImGui.Text("Records");
			ImGui.TableNextColumn();
			ImGui.Text($"{_sgnFile.Records.Count}");

			ImGui.EndTable();
		}

		ImGui.Spacing();
		ImGui.Text("📊 Data Records");
		ImGui.Separator();

		// Record selector
		if (_sgnFile.Records.Count > 0)
		{
			string[] recordLabels = new string[_sgnFile.Records.Count];
			for (int i = 0; i < _sgnFile.Records.Count; i++)
			{
				var record = _sgnFile.Records[i];
				recordLabels[i] = $"Record {i}: Width={record.Width}, Pos=({record.OffsetX},{record.OffsetY},{record.OffsetZ})";
			}

			if (ImGui.Combo("##RecordSelect", ref _selectedRecordIndex, recordLabels, recordLabels.Length))
			{
				// Selection changed
			}

			ImGui.Spacing();

			// Display selected record details
			if (_selectedRecordIndex >= 0 && _selectedRecordIndex < _sgnFile.Records.Count)
			{
				var record = _sgnFile.Records[_selectedRecordIndex];

				if (ImGui.BeginTable("##RecordDetails", 2, ImGuiTableFlags.Borders | ImGuiTableFlags.SizingFixedFit))
				{
					ImGui.TableNextColumn();
					ImGui.Text("Width");
					ImGui.TableNextColumn();
					ImGui.Text($"{record.Width} px");

					ImGui.TableNextColumn();
					ImGui.Text("Offset X");
					ImGui.TableNextColumn();
					ImGui.Text($"{record.OffsetX}");

					ImGui.TableNextColumn();
					ImGui.Text("Offset Y");
					ImGui.TableNextColumn();
					ImGui.Text($"{record.OffsetY}");

					ImGui.TableNextColumn();
					ImGui.Text("Offset Z");
					ImGui.TableNextColumn();
					ImGui.Text($"{record.OffsetZ}");

					ImGui.TableNextColumn();
					ImGui.Text("Font Name");
					ImGui.TableNextColumn();
					ImGui.Text(string.IsNullOrEmpty(record.FontName) ? "(empty)" : record.FontName);

					ImGui.TableNextColumn();
					ImGui.Text("Font File");
					ImGui.TableNextColumn();
					ImGui.Text(string.IsNullOrEmpty(record.FontFilename) ? "(empty)" : record.FontFilename);

					ImGui.TableNextColumn();
					ImGui.Text("Data Size");
					ImGui.TableNextColumn();
					ImGui.Text($"{record.TextureData.Length} bytes");

					ImGui.EndTable();
				}

				// Show texture data preview (first 128 bytes as hex)
				ImGui.Spacing();
				ImGui.Text($"🎨 Texture Data Preview (first 128 bytes)");
				ImGui.Separator();
				
				if (ImGui.BeginChild("##TextureDataPreview", new System.Numerics.Vector2(-1, 150), true))
				{
					int previewSize = Math.Min(128, record.TextureData.Length);
					for (int i = 0; i < previewSize; i += 16)
					{
						string hexLine = "";
						for (int j = 0; j < 16 && i + j < previewSize; j++)
						{
							hexLine += record.TextureData[i + j].ToString("X2") + " ";
						}
						ImGui.Text($"0x{i:X4}: {hexLine}");
					}
					ImGui.EndChild();
				}
			}
		}
		else
		{
			ImGui.TextColored(new System.Numerics.Vector4(1, 1, 0, 1), "⚠️ No valid records found in file");
		}
	}

	public TextureView GetIcon()
	{
		throw new NotImplementedException();
	}
}
