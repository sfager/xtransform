<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text"/>
<xsl:template match="book"><xsl:number format="1. "/><xsl:number format="a) " value="position()"/><xsl:number format="I " value="position() * 4"/><xsl:number format="001 " count="book"/><xsl:value-of select="@id"/><xsl:text>
</xsl:text></xsl:template>
<xsl:template match="tag"><xsl:number level="any" count="tag" format="A"/></xsl:template>
<xsl:template match="note"><xsl:apply-templates select="/library/book/tags/tag"/><xsl:number value="1234" format="1"/><xsl:number value="3.5"/><xsl:number value="0"/></xsl:template>
</xsl:stylesheet>
