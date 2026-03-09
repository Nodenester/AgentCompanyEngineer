#!/usr/bin/env python3
"""
Image Search MCP Server - Search and download free stock images from Unsplash and Pexels.

Provides tools for:
- Searching images on Unsplash and Pexels
- Downloading images to the workspace
- Getting image details and metadata
"""

import os
import sys
import json
import asyncio
import aiohttp
import logging
from pathlib import Path
from typing import Optional
from mcp.server import Server
from mcp.server.stdio import stdio_server
from mcp.types import Tool, TextContent

# Configure logging
logging.basicConfig(level=logging.INFO, format='%(asctime)s - %(levelname)s - %(message)s')
logger = logging.getLogger(__name__)

# Environment variables for API keys
UNSPLASH_ACCESS_KEY = os.environ.get("UNSPLASH_ACCESS_KEY", "")
PEXELS_API_KEY = os.environ.get("PEXELS_API_KEY", "")

# Default download directory
DOWNLOAD_DIR = Path("/workspace/projects/images")


async def search_unsplash(query: str, count: int = 10, page: int = 1) -> dict:
    """Search for images on Unsplash."""
    if not UNSPLASH_ACCESS_KEY:
        return {"error": "UNSPLASH_ACCESS_KEY not configured"}

    url = "https://api.unsplash.com/search/photos"
    headers = {"Authorization": f"Client-ID {UNSPLASH_ACCESS_KEY}"}
    params = {"query": query, "per_page": min(count, 30), "page": page}

    async with aiohttp.ClientSession() as session:
        async with session.get(url, headers=headers, params=params) as response:
            if response.status != 200:
                return {"error": f"Unsplash API error: {response.status}"}
            data = await response.json()

            results = []
            for photo in data.get("results", []):
                results.append({
                    "id": photo["id"],
                    "source": "unsplash",
                    "description": photo.get("description") or photo.get("alt_description") or "No description",
                    "photographer": photo["user"]["name"],
                    "width": photo["width"],
                    "height": photo["height"],
                    "urls": {
                        "thumb": photo["urls"]["thumb"],
                        "small": photo["urls"]["small"],
                        "regular": photo["urls"]["regular"],
                        "full": photo["urls"]["full"],
                        "raw": photo["urls"]["raw"]
                    },
                    "download_url": photo["links"]["download"],
                    "page_url": photo["links"]["html"],
                    "license": "Unsplash License (free for commercial use)"
                })

            return {
                "total": data.get("total", 0),
                "total_pages": data.get("total_pages", 0),
                "results": results
            }


async def search_pexels(query: str, count: int = 10, page: int = 1) -> dict:
    """Search for images on Pexels."""
    if not PEXELS_API_KEY:
        return {"error": "PEXELS_API_KEY not configured"}

    url = "https://api.pexels.com/v1/search"
    headers = {"Authorization": PEXELS_API_KEY}
    params = {"query": query, "per_page": min(count, 80), "page": page}

    async with aiohttp.ClientSession() as session:
        async with session.get(url, headers=headers, params=params) as response:
            if response.status != 200:
                return {"error": f"Pexels API error: {response.status}"}
            data = await response.json()

            results = []
            for photo in data.get("photos", []):
                results.append({
                    "id": str(photo["id"]),
                    "source": "pexels",
                    "description": photo.get("alt") or "No description",
                    "photographer": photo["photographer"],
                    "width": photo["width"],
                    "height": photo["height"],
                    "urls": {
                        "tiny": photo["src"]["tiny"],
                        "small": photo["src"]["small"],
                        "medium": photo["src"]["medium"],
                        "large": photo["src"]["large"],
                        "large2x": photo["src"]["large2x"],
                        "original": photo["src"]["original"]
                    },
                    "download_url": photo["src"]["original"],
                    "page_url": photo["url"],
                    "license": "Pexels License (free for commercial use)"
                })

            return {
                "total": data.get("total_results", 0),
                "total_pages": (data.get("total_results", 0) + count - 1) // count,
                "results": results
            }


async def download_image(url: str, filename: str, directory: Optional[str] = None) -> dict:
    """Download an image from a URL to the workspace."""
    save_dir = Path(directory) if directory else DOWNLOAD_DIR
    save_dir.mkdir(parents=True, exist_ok=True)

    # Ensure filename has an extension
    if not any(filename.lower().endswith(ext) for ext in ['.jpg', '.jpeg', '.png', '.gif', '.webp']):
        filename += '.jpg'

    filepath = save_dir / filename

    async with aiohttp.ClientSession() as session:
        async with session.get(url) as response:
            if response.status != 200:
                return {"error": f"Failed to download image: {response.status}"}

            content = await response.read()
            with open(filepath, 'wb') as f:
                f.write(content)

            return {
                "success": True,
                "path": str(filepath),
                "size_bytes": len(content),
                "message": f"Image saved to {filepath}"
            }


# Create the MCP server
server = Server("image-search")


@server.list_tools()
async def list_tools():
    """List available tools."""
    tools = [
        Tool(
            name="search_images",
            description="Search for free stock images from Unsplash and/or Pexels. Returns a list of images with URLs and metadata.",
            inputSchema={
                "type": "object",
                "properties": {
                    "query": {
                        "type": "string",
                        "description": "Search query (e.g., 'mountain sunset', 'office workspace', 'happy people')"
                    },
                    "source": {
                        "type": "string",
                        "enum": ["unsplash", "pexels", "both"],
                        "default": "both",
                        "description": "Which service to search (unsplash, pexels, or both)"
                    },
                    "count": {
                        "type": "integer",
                        "default": 10,
                        "minimum": 1,
                        "maximum": 30,
                        "description": "Number of results per source (max 30)"
                    },
                    "page": {
                        "type": "integer",
                        "default": 1,
                        "minimum": 1,
                        "description": "Page number for pagination"
                    }
                },
                "required": ["query"]
            }
        ),
        Tool(
            name="download_image",
            description="Download an image from a URL to the workspace. Works with any image URL.",
            inputSchema={
                "type": "object",
                "properties": {
                    "url": {
                        "type": "string",
                        "description": "URL of the image to download"
                    },
                    "filename": {
                        "type": "string",
                        "description": "Filename to save as (extension will be added if missing)"
                    },
                    "directory": {
                        "type": "string",
                        "description": "Directory to save to (default: /workspace/projects/images)"
                    }
                },
                "required": ["url", "filename"]
            }
        ),
        Tool(
            name="get_api_status",
            description="Check which image search APIs are configured and available.",
            inputSchema={
                "type": "object",
                "properties": {}
            }
        )
    ]
    return tools


@server.call_tool()
async def call_tool(name: str, arguments: dict):
    """Handle tool calls."""
    try:
        if name == "search_images":
            query = arguments.get("query", "")
            source = arguments.get("source", "both")
            count = arguments.get("count", 10)
            page = arguments.get("page", 1)

            results = {"query": query, "sources": []}

            if source in ["unsplash", "both"]:
                unsplash_results = await search_unsplash(query, count, page)
                if "error" not in unsplash_results:
                    results["sources"].append({
                        "name": "unsplash",
                        "total": unsplash_results.get("total", 0),
                        "images": unsplash_results.get("results", [])
                    })
                elif source == "unsplash":
                    return [TextContent(type="text", text=json.dumps(unsplash_results, indent=2))]

            if source in ["pexels", "both"]:
                pexels_results = await search_pexels(query, count, page)
                if "error" not in pexels_results:
                    results["sources"].append({
                        "name": "pexels",
                        "total": pexels_results.get("total", 0),
                        "images": pexels_results.get("results", [])
                    })
                elif source == "pexels":
                    return [TextContent(type="text", text=json.dumps(pexels_results, indent=2))]

            return [TextContent(type="text", text=json.dumps(results, indent=2))]

        elif name == "download_image":
            url = arguments.get("url", "")
            filename = arguments.get("filename", "")
            directory = arguments.get("directory")

            if not url or not filename:
                return [TextContent(type="text", text=json.dumps({"error": "url and filename are required"}))]

            result = await download_image(url, filename, directory)
            return [TextContent(type="text", text=json.dumps(result, indent=2))]

        elif name == "get_api_status":
            status = {
                "unsplash": {
                    "configured": bool(UNSPLASH_ACCESS_KEY),
                    "status": "ready" if UNSPLASH_ACCESS_KEY else "not configured"
                },
                "pexels": {
                    "configured": bool(PEXELS_API_KEY),
                    "status": "ready" if PEXELS_API_KEY else "not configured"
                }
            }
            return [TextContent(type="text", text=json.dumps(status, indent=2))]

        else:
            return [TextContent(type="text", text=json.dumps({"error": f"Unknown tool: {name}"}))]

    except Exception as e:
        logger.error(f"Error in {name}: {e}")
        return [TextContent(type="text", text=json.dumps({"error": str(e)}))]


async def main():
    """Run the MCP server."""
    logger.info("Starting Image Search MCP Server")
    logger.info(f"Unsplash configured: {bool(UNSPLASH_ACCESS_KEY)}")
    logger.info(f"Pexels configured: {bool(PEXELS_API_KEY)}")

    async with stdio_server() as (read_stream, write_stream):
        await server.run(read_stream, write_stream, server.create_initialization_options())


if __name__ == "__main__":
    asyncio.run(main())
