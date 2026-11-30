<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:import href="base.xsl"/>
<xsl:output method="text"/>
<xsl:template match="book"><xsl:text>[top </xsl:text><xsl:value-of select="@id"/><xsl:text>] </xsl:text><xsl:apply-imports/></xsl:template>
<xsl:template match="/"><xsl:apply-templates select="library/book[position() &lt; 3]"/></xsl:template>
</xsl:stylesheet>
